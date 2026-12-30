using eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProductDetails;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Catalog.Queries;

[Collection(PostgresTestCollection.Name)]
public sealed class GetProductDetailsQueryHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public GetProductDetailsQueryHandlerTests(
        PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Should_Return_ProductDetails_With_MainImage_And_Attributes()
    {
        await _fixture.ResetDatabaseAsync();
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext context =
            scope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetActiveAsync(
            context,
            "APL-IP16PRO-256");

        IMediator mediator =
            scope.ServiceProvider
                .GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result =
            await mediator.Send(
                new GetProductDetailsQuery(
                    _fixture.SeedData.AppleProductId));

        result.IsSuccess.Should()
            .BeTrue();

        ProductDetailsDto dto = result.Value;

        dto.Name.Should()
            .Be("Apple iPhone 16 Pro 256GB");

        dto.Sku.Should()
            .Be("APL-IP16PRO-256");

        dto.PriceAmount.Should()
            .Be(1499m);

        dto.PriceCurrency.Should()
            .Be("USD");

        dto.Images.Should()
            .HaveCount(2);

        ProductImageDto mainImage =
            dto.Images.Single(x => x.IsMain);

        mainImage.Url.Should()
            .Be("https://test.local/test/products/apple/main.jpg");

        dto.Attributes.Should()
    .ContainKey("RAM");

        dto.Attributes["RAM"]
            .ToString()
            .Should()
            .Be("8 GB");

        dto.Attributes["Storage"]
            .ToString()
            .Should()
            .Be("256 GB");
    }

    [Fact]
    public async Task Should_Return_Failure_When_Product_Not_Found()
    {
        await _fixture.ResetDatabaseAsync();
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        IMediator mediator =
            scope.ServiceProvider
                .GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result =
            await mediator.Send(
                new GetProductDetailsQuery(Guid.NewGuid()));

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }

    [Fact]
    public async Task Should_Return_Failure_For_Draft_Product()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        IMediator mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        // TestAttributesProduct — Draft по умолчанию (seed не активирует)
        Result<ProductDetailsDto> result = await mediator.Send(
            new GetProductDetailsQuery(_fixture.SeedData.TestAttributesProductId));

        result.IsSuccess.Should().BeFalse();

        // Вариант A: public catalog показывает только Active, Draft скрыт как
        // NotFound (не раскрываем существование — нельзя угадать Id «в разработке»).
        result.Error.Code.Should().Be("Products.NotFound",
            because: "вариант A: Draft скрыт как NotFound (Where(Status == Active) → null)");
    }

    [Theory]
    [InlineData(ProductStatus.Inactive)]
    [InlineData(ProductStatus.Discontinued)]
    public async Task Should_Return_NotFound_When_Product_Not_Active(
    ProductStatus status)
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db =
                setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product product = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "SONY-XPERIA1VII-512");

            product.Activate();

            if (status == ProductStatus.Inactive)
                product.Deactivate();
            else
                product.Discontinue();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        IMediator mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result = await mediator.Send(
            new GetProductDetailsQuery(_fixture.SeedData.SonyProductId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound",
           because: $"вариант A: {status} скрыт как NotFound (" +
           $"Where(Status == Active) → null)");
    }

    [Fact]
    public async Task Should_Not_Return_SoftDeleted_Active_Product()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            Product product = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "APL-IP16PRO-256");

            product.Activate();                              // Draft → Active
            product.DeductStock(product.StockQuantity);      // → StockQuantity = 0, Status Active
            product.Delete();                                // → IsDeleted = true, Status Active

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        IMediator mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result = await mediator.Send(
            new GetProductDetailsQuery(_fixture.SeedData.AppleProductId));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound",
            "soft-deleted Active product must be hidden by HasQueryFilter(!IsDeleted)");
    }

    [Fact]
    public async Task Should_Return_Images_Ordered_By_DisplayOrder()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetActiveAsync(context, "APL-IP16PRO-256");

        IMediator mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result = await mediator.Send(
            new GetProductDetailsQuery(_fixture.SeedData.AppleProductId));

        result.IsSuccess.Should().BeTrue();

        ProductDetailsDto dto = result.Value;

        dto.Images.Should().HaveCount(2);
        dto.Images.Select(i => i.DisplayOrder).Should().BeInAscendingOrder();
    }
}
