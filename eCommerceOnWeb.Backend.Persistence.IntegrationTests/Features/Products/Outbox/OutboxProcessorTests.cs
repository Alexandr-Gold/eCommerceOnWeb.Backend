using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using eCommerceOnWeb.Backend.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Outbox;

[Collection(PostgresTestCollection.Name)]
public sealed class OutboxProcessorTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public OutboxProcessorTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private Product CreateProduct(string sku) =>
        Product.Create(
            name: $"Outbox {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "OT-001",
            price: Money.Create(999.99m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Outbox processor test",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(10, 20, 5, 1));

    private async Task<Guid> SeedOutboxMessageAsync(string sku)
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        await db.OutboxMessages.ExecuteDeleteAsync();

        Product product = CreateProduct(sku);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        OutboxMessage msg = await db.OutboxMessages.SingleAsync();
        return msg.Id;
    }

    [Fact]
    public async Task ProcessBatchAsync_ShouldMarkProcessed_WhenHandlerSucceeds()
    {
        await _fixture.ResetDatabaseAsync();
        await SeedOutboxMessageAsync("OUTBOX-OK-001");

        int processed;
        await using (AsyncServiceScope act =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            OutboxProcessor processor =
                act.ServiceProvider.GetRequiredService<OutboxProcessor>();
            processed = await processor.ProcessBatchAsync(CancellationToken.None);
        }

        processed.Should().Be(1);

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        OutboxMessage msg = await db.OutboxMessages.SingleAsync();
        msg.ProcessedOnUtc.Should().NotBeNull();
        msg.RetryCount.Should().Be(0);
        msg.Error.Should().BeNull();
    }

    [Fact]
    public async Task ProcessBatchAsync_ShouldIncrementRetryCount_WhenHandlerThrows()
    {
        await _fixture.ResetDatabaseAsync();
        Guid messageId = await SeedOutboxMessageAsync("OUTBOX-FAIL-001");

        // Портим Type → Type.GetType → null → ToDomainEvent throws → MarkFailed
        await using (AsyncServiceScope corrupt =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db =
                corrupt.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE outbox_messages SET type = @p0 WHERE id = @p1",
                "Bogus.Type, BogusAssembly",
                messageId);
        }

        int processed;
        await using (AsyncServiceScope act =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            OutboxProcessor processor =
                act.ServiceProvider.GetRequiredService<OutboxProcessor>();
            processed = await processor.ProcessBatchAsync(CancellationToken.None);
        }

        processed.Should().Be(1);   // взято в батч

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        OutboxMessage msg = await verifyDb.OutboxMessages.SingleAsync();
        msg.ProcessedOnUtc.Should().BeNull();
        msg.RetryCount.Should().Be(1);
        msg.Error.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ProcessBatchAsync_ShouldDeadLetter_AfterMaxRetries()
    {
        await _fixture.ResetDatabaseAsync();
        Guid messageId = await SeedOutboxMessageAsync("OUTBOX-DEAD-001");

        await using (AsyncServiceScope corrupt =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db =
                corrupt.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE outbox_messages SET type = @p0 WHERE id = @p1",
                "Bogus.Type, BogusAssembly",
                messageId);
        }

        // 5 попыток — RetryCount → 5 (== MaxRetries)
        for (int i = 0; i < 5; i++)
        {
            await using AsyncServiceScope act =
                _fixture.ServiceProvider.CreateAsyncScope();
            OutboxProcessor processor =
                act.ServiceProvider.GetRequiredService<OutboxProcessor>();
            int processed =
                await processor.ProcessBatchAsync(CancellationToken.None);
            processed.Should().Be(1, $"attempt {i + 1}");
        }

        // 6-й вызов — сообщение не выбирается (retry_count < MaxRetries → false)
        await using (AsyncServiceScope act =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            OutboxProcessor processor =
                act.ServiceProvider.GetRequiredService<OutboxProcessor>();
            int processed =
                await processor.ProcessBatchAsync(CancellationToken.None);
            processed.Should().Be(0);
        }

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        OutboxMessage msg = await verifyDb.OutboxMessages.SingleAsync();
        msg.RetryCount.Should().Be(5);
        msg.ProcessedOnUtc.Should().BeNull();
        msg.Error.Should().NotBeNullOrEmpty();
    }
}
