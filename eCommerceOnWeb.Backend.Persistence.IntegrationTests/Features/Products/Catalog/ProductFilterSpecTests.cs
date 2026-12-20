using eCommerceOnWeb.Backend.Application.Features.Products.Specifications;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Common.Interfaces;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Catalog;
[Collection(PostgresTestCollection.Name)]
public sealed class ProductFilterSpecTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public ProductFilterSpecTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Should_Filter_Only_Active_Products()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetActiveAsync(
            db,
            "APL-IP16PRO-256",
            "SAM-S25ULTRA-512");

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(null, null, null,
                isPagingEnabled: false));

        products.Should().HaveCount(2);
        products.Should().OnlyContain(
            p => p.Status == ProductStatus.Active);
    }

    [Fact]
    public async Task Should_Filter_By_Category()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(
                categoryId: _fixture.SeedData.CategoryId,
                brandId: null,
                searchTerm: null,
                isPagingEnabled: false));

        products.Should().HaveCount(3);
        products.Should().OnlyContain(
            p => p.CategoryId == _fixture.SeedData.CategoryId);
    }

    [Fact]
    public async Task Should_Filter_By_Brand()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(
                categoryId: null,
                brandId: _fixture.SeedData.BrandId,
                searchTerm: null,
                isPagingEnabled: false));

        products.Should().HaveCount(2);
        products.Should().OnlyContain(
            p => p.BrandId == _fixture.SeedData.BrandId);
    }

    [Fact]
    public async Task Should_Search_By_Name_Without_Case_Sensitivity()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(
                categoryId: null,
                brandId: null,
                searchTerm: "sAmSuNg",
                isPagingEnabled: false));

        products.Should().ContainSingle()
            .Which.Sku.Should().Be("SAM-S25ULTRA-512");
    }

    [Fact]
    public async Task Should_Search_By_Sku()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(
                categoryId: null,
                brandId: null,
                searchTerm: "XPERIA1VII",
                isPagingEnabled: false));

        products.Should().ContainSingle()
            .Which.Sku.Should().Be("SONY-XPERIA1VII-512");
    }

    [Fact]
    public async Task Should_Order_By_Name_Then_Id()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        // Создаём второй товар с таким же Name,
        // чтобы действительно проверить ThenBy(Id).
        Product duplicate = Product.Create(
            name: "Apple iPhone 16 Pro 256GB",
            sku: "APL-IP16PRO-256-DUP",
            gtin: null,
            modelNumber: "A3293-DUP",
            price: Money.Create(1499m, "USD"),
            categoryId: _fixture.SeedData.CategoryId,
            brandId: _fixture.SeedData.BrandId,
            description: "Duplicate name for sorting test.",
            warrantyMonths: 24,
            shippingDimensions: Dimensions.Create(
                widthCm: 8,
                heightCm: 16,
                depthCm: 2,
                weightKg: 0.35m),
            initialStock: 1);

        duplicate.AddImage(
            "test/products/sorting/duplicate.jpg",
            "Duplicate iPhone image",
            0,
            true);

        db.Products.Add(duplicate);
        await db.SaveChangesAsync();

        await ProductTestDatabaseHelper.SetActiveAsync(
            db,
            "APL-IP16PRO-256-DUP");

        List<Product> products = await GetProductsAsync(
            scope,
            new ProductFilterSpec(null, null, null,
                isPagingEnabled: false));

        products.Select(p => p.Name)
            .Should()
            .BeInAscendingOrder();

        Guid[] sameNameIds = products
            .Where(p => p.Name == "Apple iPhone 16 Pro 256GB")
            .Select(p => p.Id)
            .ToArray();

        sameNameIds.Should().HaveCount(2);
        sameNameIds.Should().Equal(
            sameNameIds.OrderBy(id => id));
    }

    [Fact]
    public async Task Should_Apply_Paging_After_Sorting()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        List<Product> allProducts = await GetProductsAsync(
            scope,
            new ProductFilterSpec(null, null, null,
                isPagingEnabled: false));

        List<Product> secondPage = await GetProductsAsync(
            scope,
            new ProductFilterSpec(
                categoryId: null,
                brandId: null,
                searchTerm: null,
                pageIndex: 2,
                pageSize: 2));

        secondPage.Should().HaveCount(2);

        secondPage.Select(p => p.Id)
            .Should()
            .Equal(
                allProducts
                    .Skip(2)
                    .Take(2)
                    .Select(p => p.Id));
    }

    private static Task<List<Product>> GetProductsAsync(
        AsyncServiceScope scope,
        ProductFilterSpec specification)
    {
        IReadRepository<Product> repository =
            scope.ServiceProvider.GetRequiredService<IReadRepository<Product>>();

        return repository.ListAsync(specification);
    }
}
