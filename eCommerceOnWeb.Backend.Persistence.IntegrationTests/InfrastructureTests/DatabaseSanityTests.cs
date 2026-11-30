using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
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
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        int categories = await context.Categories.CountAsync();
        int brands = await context.Brands.CountAsync();

        categories.Should().BeGreaterThan(0);
        brands.Should().BeGreaterThan(0);

        _fixture.SeedData.CategoryId.Should().NotBeEmpty();
        _fixture.SeedData.BrandId.Should().NotBeEmpty();
        _fixture.SeedData.OtherCategoryId.Should().NotBeEmpty();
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
    public async Task ResetDatabase_ShouldRestoreSeedData()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        bool categoryExists = await context.Categories.AnyAsync(x => x.Id == _fixture.SeedData.CategoryId);
        bool brandExists = await context.Brands.AnyAsync(x => x.Id == _fixture.SeedData.BrandId);

        categoryExists.Should().BeTrue();
        brandExists.Should().BeTrue();

        bool appleProductExists = await context.Products.AnyAsync(x => x.Id == _fixture.SeedData.AppleProductId);
        bool samsungProductExists = await context.Products.AnyAsync(x => x.Id == _fixture.SeedData.SamsungProductId);
        bool sonyProductExists = await context.Products.AnyAsync(x => x.Id == _fixture.SeedData.SonyProductId);
        bool testAttributesProductExists = await context.Products.AnyAsync(x => x.Id == _fixture.SeedData.TestAttributesProductId);

        appleProductExists.Should().BeTrue();
        samsungProductExists.Should().BeTrue();
        sonyProductExists.Should().BeTrue();
        testAttributesProductExists.Should().BeTrue();
    }
}