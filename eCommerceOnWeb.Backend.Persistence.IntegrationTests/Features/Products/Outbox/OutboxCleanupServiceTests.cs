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
public sealed class OutboxCleanupServiceTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public OutboxCleanupServiceTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private Product CreateProduct(string sku) =>
        Product.Create(
            name: $"Outbox cleanup {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "OC-001",
            price: Money.Create(999.99m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Outbox cleanup test",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(10, 20, 5, 1));

    private async Task<Guid> SeedOutboxMessageAsync(
        ECommerceDbContext db,
        string sku)
    {
        Product product = CreateProduct(sku);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        OutboxMessage msg = await db.OutboxMessages
            .Where(m => m.ProcessedOnUtc == null && m.RetryCount == 0)
            .OrderByDescending(m => m.OccurredOnUtc)
            .FirstAsync();

        return msg.Id;
    }

    [Fact]
    public async Task CleanupAsync_ShouldDeleteProcessedOlderThanRetention()
    {
        await _fixture.ResetDatabaseAsync();

        Guid oldProcessedId;
        Guid recentProcessedId;
        Guid pendingId;
        Guid deadLetterId;

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            await db.OutboxMessages.ExecuteDeleteAsync();

            oldProcessedId = await SeedOutboxMessageAsync(db, "OUTBOX-OLD-001");
            recentProcessedId = await SeedOutboxMessageAsync(db, "OUTBOX-RECENT-001");
            pendingId = await SeedOutboxMessageAsync(db, "OUTBOX-PENDING-001");
            deadLetterId = await SeedOutboxMessageAsync(db, "OUTBOX-DEAD-001");

            // processed 8 дней назад (старше 7) — будет удалено
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE outbox_messages SET processed_on_utc = @p0, retry_count = 0 WHERE id = @p1",
                DateTime.UtcNow.AddDays(-8), oldProcessedId);

            // processed 1 день назад — остаётся
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE outbox_messages SET processed_on_utc = @p0, retry_count = 0 WHERE id = @p1",
                DateTime.UtcNow.AddDays(-1), recentProcessedId);

            // pending — processed_on_utc = NULL, retry_count = 0 → не трогается
            // (по умолчанию после Seed)

            // dead-letter — processed_on_utc = NULL, retry_count = MaxRetries → не трогается
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE outbox_messages SET processed_on_utc = NULL, retry_count = @p0, error = @p1 WHERE id = @p2",
                OutboxProcessor.MaxRetries, "dead letter", deadLetterId);
        }

        int deleted;
        await using (AsyncServiceScope act = _fixture.ServiceProvider.CreateAsyncScope())
        {
            OutboxCleanupService cleanup =
                act.ServiceProvider.GetRequiredService<OutboxCleanupService>();
            deleted = await cleanup.CleanupAsync();
        }

        deleted.Should().Be(1,
            "только processed 8 дней назад подпадает под retention 7 дней");

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        int remaining = await verifyDb.OutboxMessages.CountAsync();
        remaining.Should().Be(3,
            "recent processed + pending + dead-letter остаются");

        (await verifyDb.OutboxMessages.AnyAsync(m => m.Id == oldProcessedId))
            .Should().BeFalse("старый processed удалён");
        (await verifyDb.OutboxMessages.AnyAsync(m => m.Id == recentProcessedId))
            .Should().BeTrue("recent processed остаётся");
        (await verifyDb.OutboxMessages.AnyAsync(m => m.Id == pendingId))
            .Should().BeTrue("pending (processed_on_utc IS NULL) не трогается");
        (await verifyDb.OutboxMessages.AnyAsync(m => m.Id == deadLetterId))
            .Should().BeTrue("dead-letter (retry_count >= MaxRetries) не трогается — ручной review");
    }

    [Fact]
    public async Task CleanupAsync_ShouldReturnZero_WhenNothingToDelete()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await db.OutboxMessages.ExecuteDeleteAsync();
        }

        int deleted;
        await using (AsyncServiceScope act = _fixture.ServiceProvider.CreateAsyncScope())
        {
            OutboxCleanupService cleanup =
                act.ServiceProvider.GetRequiredService<OutboxCleanupService>();
            deleted = await cleanup.CleanupAsync();
        }

        deleted.Should().Be(0);
    }
}
