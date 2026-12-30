using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeactivateProduct;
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
public sealed class DeactivateProductCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public DeactivateProductCommandHandlerTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private async Task<Guid> SeedActiveProductAsync(ECommerceDbContext db, string sku)
    {
        Product product = Product.Create(
            name: $"Deactivate Test {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "DEACT-MODEL-001",
            price: Money.Create(100m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Test description",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(1, 1, 1, 1));

        product.AddImage($"products/{sku}/main.jpg", "Main", 0, setAsMain: true);
        product.Activate();

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    [Fact]
    public async Task Handle_ShouldDeactivate_WhenProductIsActive()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedActiveProductAsync(db, "DEACT-OK-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeactivateProductCommand(productId));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        Product reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .SingleAsync(p => p.Id == productId);

        reloaded.Status.Should().Be(ProductStatus.Inactive);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidStatusTransition_WhenDraft()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product draft = Product.Create(
                name: "Draft Product",
                sku: "DEACT-DRAFT-001",
                gtin: null,
                modelNumber: "M1",
                price: Money.Create(100m, "USD"),
                categoryId: _fixture.SeedData.CategoryId,
                brandId: _fixture.SeedData.BrandId,
                description: "desc",
                warrantyMonths: 12,
                shippingDimensions: Dimensions.Create(1, 1, 1, 1));

            db.Products.Add(draft);
            await db.SaveChangesAsync();
            productId = draft.Id;
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeactivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.InvalidStatusTransition");
    }

    [Fact]
    public async Task Handle_ShouldReturnTerminal_WhenDiscontinued()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedActiveProductAsync(db, "DEACT-DISC-001");

            Product product = await db.Products.SingleAsync(p => p.Id == productId);
            product.Discontinue();
            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeactivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.Terminal");
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenAlreadyInactive()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedActiveProductAsync(db, "DEACT-TWICE-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result first = await sender.Send(new DeactivateProductCommand(productId));
        Result second = await sender.Send(new DeactivateProductCommand(productId));

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DeactivateProductCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }
}
