using eCommerceOnWeb.Backend.Application.Features.Products.Queries.GetProductDetails;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products;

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
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        IMediator mediator =
            scope.ServiceProvider
                .GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result =
            await mediator.Send(
                new GetProductDetailsQuery(Guid.NewGuid()));

        result.IsSuccess.Should()
            .BeFalse();
    }

    [Fact]
    public async Task Should_Return_Failure_For_Draft_Product()
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        IMediator mediator =
            scope.ServiceProvider
                .GetRequiredService<IMediator>();

        Result<ProductDetailsDto> result =
            await mediator.Send(
                new GetProductDetailsQuery(
                    _fixture.SeedData.TestAttributesProductId));

        result.IsSuccess.Should()
            .BeFalse();
    }
}