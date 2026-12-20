using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.InfrastructureTests;

[Collection(PostgresTestCollection.Name)]
public sealed class DatabaseSanityTests : IAsyncLifetime
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public DatabaseSanityTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public void ConnectionString_ShouldPointToTestDatabase()
    {
        _fixture.ConnectionString.Should().NotBeNullOrWhiteSpace();

        NpgsqlConnectionStringBuilder builder = new(_fixture.ConnectionString);

        builder.Database.Should().NotBeNullOrWhiteSpace();
        builder.Database.Should().Be("ecommerce_test_db");
    }

    [Fact]
    public async Task SeedData_ShouldCreateRequiredReferenceData()
    {
        // Arrange
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext context =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        // Act
        int categories = await context.Categories.CountAsync();
        int brands = await context.Brands.CountAsync();

        // Assert: минимум — обе категории (Electronics, Accessories)
        // и все 3 бренда (Apple, Samsung, Sony) из TestDataSeeder.
        categories.Should().BeGreaterThanOrEqualTo(2,
     because: "TestDataSeeder создаёт Electronics + Accessories");

        brands.Should().BeGreaterThanOrEqualTo(3,
            because: "TestDataSeeder создаёт Apple + Samsung + Sony");

        // Проверка, что SeedData.*Id указывают на РЕАЛЬНО существующие записи
        // в БД (не устаревшие Guid после рефакторинга сидера).
        Guid[] categoryIds =
        [
            _fixture.SeedData.CategoryId,
            _fixture.SeedData.OtherCategoryId
        ];

        Guid[] brandIds =
        [
            _fixture.SeedData.BrandId,
            _fixture.SeedData.SamsungBrandId,
            _fixture.SeedData.SonyBrandId
        ];

        categoryIds.Should().OnlyContain(id => id != Guid.Empty,
            because: "SeedData.*CategoryId должны быть заполнены");

        brandIds.Should().OnlyContain(id => id != Guid.Empty,
            because: "SeedData.*BrandId должны быть заполнены");

        int existingCategories = await context.Categories
            .CountAsync(c => categoryIds.Contains(c.Id));

        existingCategories.Should().Be(categoryIds.Length,
            because: "обе категории из SeedData должны существовать в БД " +
                     "(иначе SeedData устарел после рефакторинга сидера)");

        int existingBrands = await context.Brands
            .CountAsync(b => brandIds.Contains(b.Id));

        existingBrands.Should().Be(brandIds.Length,
            because: "все 3 бренда из SeedData должны существовать в БД");

        // Дополнительно: проверить Slug / Name (не только Id)
        Category electronics = await context.Categories
            .SingleAsync(c => c.Id == _fixture.SeedData.CategoryId);

        electronics.Name.Should().Be("Electronics");
        electronics.Slug.Should().Be("electronics");

        Category accessories = await context.Categories
            .SingleAsync(c => c.Id == _fixture.SeedData.OtherCategoryId);

        accessories.Name.Should().Be("Accessories");
        accessories.Slug.Should().Be("accessories");

        Brand apple = await context.Brands
            .SingleAsync(b => b.Id == _fixture.SeedData.BrandId);

        apple.Name.Should().Be("Apple");
        apple.Slug.Should().Be("apple");
    }

    [Fact]
    public async Task SeedData_ShouldCreateProductData()
    {
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        int products = await context.Products.CountAsync();
        products.Should().Be(4);

        Product apple = await context.Products.SingleAsync(x => x.Id == _fixture.SeedData.AppleProductId);
        apple.Sku.Should().Be("APL-IP16PRO-256");
        apple.Name.Should().Contain("iPhone");

        Product samsung = await context.Products.SingleAsync(x => x.Id == _fixture.SeedData.SamsungProductId);
        samsung.Sku.Should().Be("SAM-S25ULTRA-512");
        samsung.Name.Should().Contain("Samsung");

        Product sony = await context.Products.SingleAsync(x => x.Id == _fixture.SeedData.SonyProductId);
        sony.Sku.Should().Be("SONY-XPERIA1VII-512");
        sony.Name.Should().Contain("Sony");

        Product testAttributes = await context.Products.SingleAsync(x => x.Id == _fixture.SeedData.TestAttributesProductId);
        testAttributes.Sku.Should().Be("TEST-ATTR-001");
        testAttributes.Name.Should().Contain("Test Attributes");
    }

    [Fact]
    public async Task ResetDatabase_ShouldRemoveExtraProducts_AndRestoreSeedData()
    {
        // Arrange: создать extra product
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext setupDb = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product extra = Product.Create(
                name: "Extra Product", sku: "EXTRA-SKU-001", gtin: null,
                modelNumber: "EXTRA",
                price: Money.Create(100m, "USD"),
                categoryId: _fixture.SeedData.CategoryId,
                brandId: _fixture.SeedData.BrandId,
                description: "extra", warrantyMonths: 12,
                shippingDimensions: Dimensions.Create(1, 1, 1, 1));
            setupDb.Products.Add(extra);
            await setupDb.SaveChangesAsync();
        }

        // Act
        await _fixture.ResetDatabaseAsync();

        // Assert: extra удалён, seeds восстановлены
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        (await context.Products.CountAsync()).Should().Be(4,
            because: "Respawn TRUNCATE products, потом seed → ровно 4");

        (await context.Products.AnyAsync(p => p.Sku == "EXTRA-SKU-001")).Should().BeFalse(
            because: "extra product должен быть удалён TRUNCATE");
    }
}
