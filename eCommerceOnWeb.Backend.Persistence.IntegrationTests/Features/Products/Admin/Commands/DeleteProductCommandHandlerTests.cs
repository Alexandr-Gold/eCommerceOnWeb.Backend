using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeleteProduct;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Admin.Commands;

[Collection(PostgresTestCollection.Name)]
public sealed class DeleteProductCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public DeleteProductCommandHandlerTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private async Task<Guid> SeedProductAsync(
        ECommerceDbContext db,
        string sku,
        int stock = 0,
        bool discontinued = false)
    {
        Product product = Product.Create(
            name: $"Delete Test {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "DEL-MODEL-001",
            price: Money.Create(100m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Test description",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(1, 1, 1, 1),
            initialStock: stock);

        if (discontinued)
        {
            product.Discontinue();
        }

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    [Fact]
    public async Task Handle_ShouldSoftDelete_WhenStockIsZero()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "DEL-OK-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeleteProductCommand(productId));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        Product reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .SingleAsync(p => p.Id == productId);

        reloaded.IsDeleted.Should().BeTrue();
        reloaded.DeletedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_ShouldSoftDelete_WhenDiscontinuedEvenWithStock()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "DEL-DISC-001", stock: 10, discontinued: true);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeleteProductCommand(productId));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        Product reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .SingleAsync(p => p.Id == productId);

        reloaded.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnCannotDeleteWithStock_WhenStockAndNotTerminal()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "DEL-STOCK-001", stock: 10);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeleteProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.CannotDeleteWithStock");
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenAlreadyDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "DEL-TWICE-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result first = await sender.Send(new DeleteProductCommand(productId));
        Result second = await sender.Send(new DeleteProductCommand(productId));

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeleteProductCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }
}
