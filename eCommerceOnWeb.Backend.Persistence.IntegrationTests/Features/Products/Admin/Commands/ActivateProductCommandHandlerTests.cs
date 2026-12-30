using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.ActivateProduct;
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
public sealed class ActivateProductCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public ActivateProductCommandHandlerTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private async Task<Guid> SeedProductAsync(
        ECommerceDbContext db,
        string sku,
        string? description = "Test description",
        decimal price = 100m,
        int stock = 0,
        bool withMainImage = true)
    {
        Product product = Product.Create(
            name: $"Activate Test {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "ACT-MODEL-001",
            price: Money.Create(price, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: description,
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(1, 1, 1, 1),
            initialStock: stock);

        if (withMainImage)
        {
            product.AddImage(
                $"products/{sku}/main.jpg", "Main", 0, setAsMain: true);
        }

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    [Fact]
    public async Task Handle_ShouldActivate_WhenAllRequirementsMet()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-OK-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(productId));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        Product reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .SingleAsync(p => p.Id == productId);

        reloaded.Status.Should().Be(ProductStatus.Active);
    }

    [Fact]
    public async Task Handle_ShouldReturnMissingDescription_WhenDescriptionEmpty()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-NO-DESC-001", description: "");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.MissingDescription");
    }

    [Fact]
    public async Task Handle_ShouldReturnMissingPrice_WhenPriceZero()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-NO-PRICE-001", price: 0m);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.MissingPrice");
    }

    [Fact]
    public async Task Handle_ShouldReturnMissingMainImage_WhenNoImages()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-NO-IMG-001", withMainImage: false);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.MissingMainImage");
    }

    [Fact]
    public async Task Handle_ShouldReturnDeleted_WhenProductIsSoftDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-DELETED-001");

            Product product = await db.Products.SingleAsync(p => p.Id == productId);
            product.Delete();
            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.Deleted");
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenAlreadyActive()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedProductAsync(db, "ACT-TWICE-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result first = await sender.Send(new ActivateProductCommand(productId));
        Result second = await sender.Send(new ActivateProductCommand(productId));

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new ActivateProductCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }
}
