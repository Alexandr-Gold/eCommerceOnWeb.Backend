using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate.Events;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Outbox;

[Collection(PostgresTestCollection.Name)]
public sealed class OutboxMessageSaveChangesTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public OutboxMessageSaveChangesTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldCreateOutboxMessage_WhenProductCreated()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        // Seed может создавать outbox-записи (если идёт через Product.Create + SaveChangesAsync).
        // Очищаем — тест проверяет только свою новую запись.
        await db.OutboxMessages.ExecuteDeleteAsync();

        const string sku = "OUTBOX-TEST-001";

        Product product = Product.Create(
            name: "Outbox Test Product",
            sku: sku,
            gtin: null,
            modelNumber: "OT-001",
            price: Money.Create(999.99m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Outbox test",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(10, 20, 5, 1));

        db.Products.Add(product);
        await db.SaveChangesAsync();

        OutboxMessage msg = await db.OutboxMessages.SingleAsync();

        msg.Id.Should().NotBeEmpty();
        msg.Type.Should().Contain(nameof(ProductCreatedEvent));
        msg.Content.Should().Contain(sku);
        msg.OccurredOnUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        msg.ProcessedOnUtc.Should().BeNull();
        msg.Error.Should().BeNull();
        msg.RetryCount.Should().Be(0);

        // Content — валидный JSON, десериализуется обратно
        DomainEvent restored = msg.ToDomainEvent();
        restored.Should().BeOfType<ProductCreatedEvent>();
        ((ProductCreatedEvent)restored).Sku.Should().Be(sku);
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldRollbackOutbox_WhenBusinessSaveFails()
    {
        await _fixture.ResetDatabaseAsync();

        const string sku = "DUP-SKU-001";

        // Setup: очистить outbox, создать продукт 1 (валидный) → 1 outbox-строка
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await db.OutboxMessages.ExecuteDeleteAsync();

            Product p1 = Product.Create(
                name: "Product 1",
                sku: sku,
                gtin: null,
                modelNumber: "M1",
                price: Money.Create(100m, "USD"),
                categoryId: _fixture.SeedData.CategoryId,
                brandId: _fixture.SeedData.BrandId,
                description: "d1",
                warrantyMonths: 12,
                shippingDimensions: Dimensions.Create(1, 1, 1, 1));
            db.Products.Add(p1);
            await db.SaveChangesAsync();
        }

        // Act: продукт 2 с тем же SKU → DbUpdateException → транзакция откатывается
        await using (AsyncServiceScope act = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = act.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product p2 = Product.Create(
                name: "Product 2",
                sku: sku,
                gtin: null,
                modelNumber: "M2",
                price: Money.Create(200m, "USD"),
                categoryId: _fixture.SeedData.CategoryId,
                brandId: _fixture.SeedData.BrandId,
                description: "d2",
                warrantyMonths: 12,
                shippingDimensions: Dimensions.Create(1, 1, 1, 1));
            db.Products.Add(p2);

            Func<Task> actAsync = async () => await db.SaveChangesAsync();
            await actAsync.Should().ThrowAsync<DbUpdateException>();
        }

        // Assert: outbox содержит ровно 1 строку (от p1). Строка p2 откатилась.
        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        int outboxCount = await verifyDb.OutboxMessages.CountAsync();
        outboxCount.Should().Be(1,
            "outbox-строка от p2 не должна сохраниться — транзакция откатилась");
    }
}
