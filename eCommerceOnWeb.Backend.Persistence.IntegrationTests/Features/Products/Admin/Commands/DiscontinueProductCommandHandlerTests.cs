using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DiscontinueProduct;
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
public sealed class DiscontinueProductCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public DiscontinueProductCommandHandlerTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    private async Task<Guid> SeedDraftProductAsync(ECommerceDbContext db, string sku)
    {
        Product product = Product.Create(
            name: $"Discontinue Test {sku}",
            sku: sku,
            gtin: null,
            modelNumber: "DISC-MODEL-001",
            price: Money.Create(100m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Test description",
            warrantyMonths: 12,
            shippingDimensions: Dimensions.Create(1, 1, 1, 1));

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    [Fact]
    public async Task Handle_ShouldDiscontinue_WhenDraft()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedDraftProductAsync(db, "DISC-OK-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(
            new DiscontinueProductCommand(productId, Reason: "End of life"));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        Product reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .SingleAsync(p => p.Id == productId);

        reloaded.Status.Should().Be(ProductStatus.Discontinued);
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_WhenAlreadyDiscontinued()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedDraftProductAsync(db, "DISC-TWICE-001");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result first = await sender.Send(new DiscontinueProductCommand(productId));
        Result second = await sender.Send(new DiscontinueProductCommand(productId));

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReturnDeleted_WhenProductIsSoftDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId;
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            productId = await SeedDraftProductAsync(db, "DISC-DELETED-001");

            Product product = await db.Products.SingleAsync(p => p.Id == productId);
            product.Delete();
            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DiscontinueProductCommand(productId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.Deleted");
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result result = await sender.Send(new DiscontinueProductCommand(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }
}
