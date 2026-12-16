using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.CreateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UpdateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Admin.Commands;

[Collection(PostgresTestCollection.Name)]
public sealed class UpdateProductCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public UpdateProductCommandHandlerTests(
        PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }
    [Fact]
    public async Task UpdateProduct_ShouldPersistChanges_WhenCommandIsValid()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync(
            "UPDATE-SKU-001",
            "1234567890123");

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateValidUpdateCommand(
                productId,
                sku: "UPDATED-SKU-001",
                gtin: "1234567890124");

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        await using AsyncServiceScope verifyScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            verifyScope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        product.Name.Should()
            .Be("Updated Product");

        product.Description.Should()
            .Be("Updated description");

        product.Sku.Should()
            .Be("UPDATED-SKU-001");

        product.Gtin.Should()
            .Be("1234567890124");

        product.ModelNumber.Should()
            .Be("UPDATED-MODEL");

        product.Price.Amount.Should()
            .Be(1999.99m);

        product.Price.Currency.Should()
            .Be("EUR");

        product.WarrantyMonths.Should()
            .Be(24);

        product.ShippingDimensions.WidthCm.Should()
            .Be(20);

        product.ShippingDimensions.HeightCm.Should()
            .Be(30);

        product.ShippingDimensions.DepthCm.Should()
            .Be(10);

        product.ShippingDimensions.WeightKg.Should()
            .Be(2);

        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(16);

        product.Status.Should()
            .Be(ProductStatus.Draft);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenNewSkuAlreadyExists()
    {
        await _fixture.ResetDatabaseAsync();

        Guid firstProductId = await CreateProductAsync(
            "UPDATE-SKU-001",
            "1234567890123");

        await CreateProductAsync(
            "EXISTING-SKU-001",
            "8888888888888");

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider.GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateValidUpdateCommand(
                firstProductId,
                sku: "EXISTING-SKU-001",
                gtin: "9999999999999");

        Result result = await sender.Send(command);

        result.IsFailure.Should().BeTrue();

        result.Error.Code.Should()
            .Be("Products.SkuAlreadyExists");

        await VerifyProductUnchanged(firstProductId);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenNewGtinAlreadyExists()
    {
        await _fixture.ResetDatabaseAsync();

        Guid firstProductId = await CreateProductAsync(
            "UPDATE-GTIN-001",
            "1234567890123");

        Guid secondProductId = await CreateProductAsync(
            "EXISTING-GTIN-001",
            "9999999999999");

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider.GetRequiredService<ISender>();

        ECommerceDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        UpdateProductCommand command = CreateValidUpdateCommand(
            productId: firstProductId,
            sku: "UPDATED-GTIN-001",
            gtin: "9999999999999");

        Result result = await sender.Send(command);

        result.IsFailure.Should().BeTrue();

        result.Error.Code.Should()
            .Be("Products.GtinAlreadyExists");

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == firstProductId);

        // состояние первого товара не изменилось
        product.Sku.Should().Be("UPDATE-GTIN-001");
        product.Gtin.Should().Be("1234567890123");

        product.Name.Should().Be("Test Product For Update");

        product.Price.Amount.Should().Be(999.99m);
        product.Price.Currency.Should().Be("USD");

        product.Description.Should()
            .Be("Product for update integration test");
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenProductDoesNotExist()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider.GetRequiredService<ISender>();

        Guid missingProductId = Guid.NewGuid();

        UpdateProductCommand command = CreateValidUpdateCommand(
            productId: missingProductId);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should().BeTrue();

        result.Error.Code.Should().Be("Products.NotFound");
    }

    private async Task<Guid> CreateProductAsync(
        string sku,
        string? gtin = null)
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider.GetRequiredService<ISender>();

        CreateProductCommand command = new(
            Name: "Test Product For Update",
            Description: "Product for update integration test",
            Sku: sku,
            Gtin: gtin,
            ModelNumber: "UPDATE-TEST-001",

            PriceAmount: 999.99m,
            PriceCurrency: "USD",

            CategoryId: _fixture.SeedData.CategoryId,
            BrandId: _fixture.SeedData.BrandId,

            WarrantyMonths: 12,

            DimWidthCm: 10m,
            DimHeightCm: 20m,
            DimDepthCm: 5m,
            DimWeightKg: 1.5m,

            InitialStock: 10,

            Attributes:
            [
                new ProductAttributeDto(
                "ram",
                JsonTestHelper.CreateJsonElement("8"))
            ]);

        Result<Guid> result = await sender.Send(command);

        result.IsSuccess.Should().BeTrue();

        result.Value.Should().NotBeEmpty();

        return result.Value;
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenProductIsDeleted()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync(
            "DELETED-SKU-001",
            "1234567890123");

        await using (AsyncServiceScope deleteScope =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext dbContext =
                deleteScope.ServiceProvider
                    .GetRequiredService<ECommerceDbContext>();

            Product product = await dbContext.Products
                .SingleAsync(x => x.Id == productId);

            // Current domain rule:
            // Discontinued products can be soft-deleted even with stock.
            // This is a temporary compromise until WriteOffStock is implemented.
            product.Discontinue();

            product.Delete();

            await dbContext.SaveChangesAsync();
        }

        await using AsyncServiceScope updateScope =
             _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateValidUpdateCommand(productId);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should().BeTrue();

        result.Error.Code.Should()
            .Be("Products.Deleted");
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenProductIsDiscontinued()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync(
            "DISCONTINUED-SKU-001",
            "1234567890123");

        await using (AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext dbContext =
                scope.ServiceProvider
                    .GetRequiredService<ECommerceDbContext>();

            Product product = await dbContext.Products
                .SingleAsync(x => x.Id == productId);

            product.Discontinue();

            await dbContext.SaveChangesAsync();
        }

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateValidUpdateCommand(productId);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.Terminal");
    }

    [Fact]
    public async Task UpdateProduct_ShouldUpdatePrice_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                priceAmount: 1999.99m);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        Product product = await GetProductAsync(productId);

        product.Price.Amount.Should()
            .Be(1999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.Name.Should()
            .Be("Test Product For Update");

        product.Description.Should()
            .Be("Product for update integration test");

        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        product.WarrantyMonths.Should()
            .Be(12);

        product.ShippingDimensions.WidthCm.Should()
            .Be(10);

        product.ShippingDimensions.HeightCm.Should()
            .Be(20);

        product.ShippingDimensions.DepthCm.Should()
            .Be(5);

        product.ShippingDimensions.WeightKg.Should()
            .Be(1.5m);

        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingSku_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku: "ACTIVE-SKU-002",
                gtin);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.InvalidStatusTransition");

        Product product = await GetProductAsync(productId);

        // SKU не изменился
        product.Sku.Should()
            .Be(sku);

        // Active состояние сохранено
        product.Status.Should()
            .Be(ProductStatus.Active);

        // Цена не изменилась
        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingGtin_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-GTIN-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin: "9999999999999");

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.InvalidStatusTransition");

        Product product = await GetProductAsync(productId);

        // GTIN не изменился
        product.Gtin.Should()
            .Be(gtin);

        // SKU не изменился
        product.Sku.Should()
            .Be(sku);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);

        // Остальные данные остались прежними
        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingModelNumber_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-MODEL-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            scope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                modelNumber: "NEW-MODEL-001");

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.InvalidStatusTransition");

        await using AsyncServiceScope verifyScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            verifyScope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        // ModelNumber не изменился
        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        // Identity-поля остались прежними
        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);

        // Цена не изменилась
        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingCategory_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-CATEGORY-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                categoryId: _fixture.SeedData.OtherCategoryId);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.InvalidStatusTransition");

        await using AsyncServiceScope verifyScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            verifyScope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        // Category не изменился
        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingBrand_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-BRAND-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                brandId: _fixture.SeedData.SamsungBrandId);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should()
            .BeTrue();

        result.Error.Code.Should()
            .Be("Products.InvalidStatusTransition");

        await using AsyncServiceScope verifyScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            verifyScope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        // Brand не изменился
        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldUpdateDescription_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-DESCRIPTION-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                description: "Updated description for active product");

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        Product product = await GetProductAsync(productId);

        // Description изменилось
        product.Description.Should()
            .Be("Updated description for active product");

        // Identity-поля НЕ изменились
        product.Name.Should()
            .Be("Test Product For Update");

        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Остальные presentation-поля НЕ изменились
        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.WarrantyMonths.Should()
            .Be(12);

        product.ShippingDimensions.WidthCm.Should()
            .Be(10m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(20m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(5m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(1.5m);

        // Attributes остались прежними
        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(8);

        // Update не меняет lifecycle
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldUpdateWarranty_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-WARRANTY-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                warrantyMonths: 24);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        Product product = await GetProductAsync(productId);

        // Warranty изменилась
        product.WarrantyMonths.Should()
            .Be(24);

        // Identity-поля НЕ изменились
        product.Name.Should()
            .Be("Test Product For Update");

        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Остальные presentation-поля НЕ изменились
        product.Description.Should()
            .Be("Product for update integration test");

        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.ShippingDimensions.WidthCm.Should()
            .Be(10m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(20m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(5m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(1.5m);

        // Attributes остались прежними
        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(8);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldUpdateDimensions_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-DIMENSIONS-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                widthCm: 20m,
                heightCm: 30m,
                depthCm: 10m,
                weightKg: 2m);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        Product product = await GetProductAsync(productId);

        // Dimensions изменились
        product.ShippingDimensions.WidthCm.Should()
            .Be(20m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(30m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(10m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(2m);

        // Identity-поля НЕ изменились
        product.Name.Should()
            .Be("Test Product For Update");

        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Остальные presentation-поля НЕ изменились
        product.Description.Should()
            .Be("Product for update integration test");

        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.WarrantyMonths.Should()
            .Be(12);

        // Attributes остались прежними
        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(8);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldUpdateAttributes_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-ATTRIBUTES-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            sku,
            gtin);

        await ActivateProductAsync(productId);

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        IReadOnlyCollection<ProductAttributeDto> attributes =
        [
            new ProductAttributeDto(
            "ram",
            JsonSerializer.SerializeToElement(16))
        ];

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku,
                gtin,
                attributes: attributes);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        Product product = await GetProductAsync(productId);

        // Attributes изменились
        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(16);

        // Identity-поля НЕ изменились
        product.Name.Should()
            .Be("Test Product For Update");

        product.Sku.Should()
            .Be(sku);

        product.Gtin.Should()
            .Be(gtin);

        product.ModelNumber.Should()
            .Be("UPDATE-TEST-001");

        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Остальные presentation-поля НЕ изменились
        product.Description.Should()
            .Be("Product for update integration test");

        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.WarrantyMonths.Should()
            .Be(12);

        product.ShippingDimensions.WidthCm.Should()
            .Be(10m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(20m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(5m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(1.5m);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Active);
    }

    [Fact]
    public async Task UpdateProduct_ShouldPersistChanges_WhenProductIsInactive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string oldSku = "INACTIVE-SKU-001";
        const string oldGtin = "1234567890123";

        Guid productId = await CreateProductAsync(
            oldSku,
            oldGtin);

        await ActivateProductAsync(productId);

        // Переводим товар в Inactive
        await using (AsyncServiceScope deactivateScope =
            _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext deactivateDbContext =
                deactivateScope.ServiceProvider
                    .GetRequiredService<ECommerceDbContext>();

            Product inactiveProduct = await deactivateDbContext.Products
                .SingleAsync(x => x.Id == productId);

            inactiveProduct.Deactivate();

            await deactivateDbContext.SaveChangesAsync();
        }

        await using AsyncServiceScope updateScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender =
            updateScope.ServiceProvider
                .GetRequiredService<ISender>();

        UpdateProductCommand command =
            CreateActiveUpdateCommand(
                productId,
                sku: "INACTIVE-UPDATED-SKU-001",
                gtin: "1234567890124",
                name: "Updated Inactive Product",
                description: "Updated inactive description",
                modelNumber: "UPDATED-INACTIVE-MODEL",
                priceAmount: 1999.99m,
                priceCurrency: "EUR",
                warrantyMonths: 24,
                widthCm: 20m,
                heightCm: 30m,
                depthCm: 10m,
                weightKg: 2m,
                attributes:
                [
                    new ProductAttributeDto(
                    "ram",
                    JsonSerializer.SerializeToElement(16))
                ]);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should()
            .BeTrue();

        await using AsyncServiceScope verifyScope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            verifyScope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        // Identity-поля изменились
        product.Name.Should()
            .Be("Updated Inactive Product");

        product.Sku.Should()
            .Be("INACTIVE-UPDATED-SKU-001");

        product.Gtin.Should()
            .Be("1234567890124");

        product.ModelNumber.Should()
            .Be("UPDATED-INACTIVE-MODEL");

        product.CategoryId.Should()
            .Be(_fixture.SeedData.CategoryId);

        product.BrandId.Should()
            .Be(_fixture.SeedData.BrandId);

        // Presentation-поля изменились
        product.Description.Should()
            .Be("Updated inactive description");

        product.Price.Amount.Should()
            .Be(1999.99m);

        product.Price.Currency.Should()
            .Be("EUR");

        product.WarrantyMonths.Should()
            .Be(24);

        product.ShippingDimensions.WidthCm.Should()
            .Be(20m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(30m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(10m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(2m);

        product.Attributes
            .TryGetValue("ram", out long ram)
            .Should()
            .BeTrue();

        ram.Should()
            .Be(16);

        // Lifecycle не изменился
        product.Status.Should()
            .Be(ProductStatus.Inactive);
    }

    private UpdateProductCommand CreateValidUpdateCommand(
         Guid productId,
         string sku = "UPDATED-SKU-001",
         string? gtin = "1234567890124")
    {
        return new UpdateProductCommand(
            productId,

            Name: "Updated Product",
            Description: "Updated description",

            Sku: sku,
            Gtin: gtin,
            ModelNumber: "UPDATED-MODEL",

            CategoryId: _fixture.SeedData.CategoryId,
            BrandId: _fixture.SeedData.BrandId,

            PriceAmount: 1999.99m,
            PriceCurrency: "EUR",

            WarrantyMonths: 24,

            DimWidthCm: 20,
            DimHeightCm: 30,
            DimDepthCm: 10,
            DimWeightKg: 2,

            Attributes:
            [
                new ProductAttributeDto(
                "ram",
                JsonSerializer.SerializeToElement(16))
            ]);
    }

    private async Task VerifyProductUnchanged(Guid productId)
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);

        product.Name.Should()
            .Be("Test Product For Update");

        product.Description.Should()
            .Be("Product for update integration test");

        product.Price.Amount.Should()
            .Be(999.99m);

        product.Price.Currency.Should()
            .Be("USD");

        product.WarrantyMonths.Should()
            .Be(12);

        product.ShippingDimensions.WidthCm.Should()
            .Be(10m);

        product.ShippingDimensions.HeightCm.Should()
            .Be(20m);

        product.ShippingDimensions.DepthCm.Should()
            .Be(5m);

        product.ShippingDimensions.WeightKg.Should()
            .Be(1.5m);
    }

    private async Task ActivateProductAsync(Guid productId)
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            scope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        Product product = await dbContext.Products
            .Include(x => x.Images)
            .SingleAsync(x => x.Id == productId);

        product.AddImage(
            $"products/{productId:N}/main.webp",
            "Main image",
            0,
            true);

        product.Activate();

        await dbContext.SaveChangesAsync();
    }

    private UpdateProductCommand CreateActiveUpdateCommand(
    Guid productId,
    string sku,
    string? gtin,
    string name = "Test Product For Update",
    string description = "Product for update integration test",
    string modelNumber = "UPDATE-TEST-001",
    Guid? categoryId = null,
    Guid? brandId = null,
    decimal priceAmount = 999.99m,
    string priceCurrency = "USD",
    int warrantyMonths = 12,
    decimal widthCm = 10m,
    decimal heightCm = 20m,
    decimal depthCm = 5m,
    decimal weightKg = 1.5m,
    IReadOnlyCollection<ProductAttributeDto>? attributes = null)
    {
        return new UpdateProductCommand(
            productId,

            Name: name,
            Description: description,

            Sku: sku,
            Gtin: gtin,
            ModelNumber: modelNumber,

            CategoryId: categoryId ?? _fixture.SeedData.CategoryId,
            BrandId: brandId ?? _fixture.SeedData.BrandId,

            PriceAmount: priceAmount,
            PriceCurrency: priceCurrency,

            WarrantyMonths: warrantyMonths,

            DimWidthCm: widthCm,
            DimHeightCm: heightCm,
            DimDepthCm: depthCm,
            DimWeightKg: weightKg,

            Attributes:
                attributes ??
                [
                    new ProductAttributeDto(
                    "ram",
                    JsonSerializer.SerializeToElement(8))
                ]);
    }

    private async Task<Product> GetProductAsync(Guid productId)
    {
        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext dbContext =
            scope.ServiceProvider
                .GetRequiredService<ECommerceDbContext>();

        return await dbContext.Products
            .AsNoTracking()
            .SingleAsync(x => x.Id == productId);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenChangingName_WhenProductIsActive()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "ACTIVE-NAME-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(sku, gtin);
        await ActivateProductAsync(productId);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        UpdateProductCommand command = CreateActiveUpdateCommand(
            productId,
            sku,
            gtin,
            name: "New Name For Active Product");   // ← CHANGED (identity)

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.InvalidStatusTransition");

        Product product = await GetProductAsync(productId);

        // Name не изменился
        product.Name.Should().Be("Test Product For Update");

        // Lifecycle не изменился
        product.Status.Should().Be(ProductStatus.Active);

        // Остальное не тронуто
        product.Price.Amount.Should().Be(999.99m);
        product.Price.Currency.Should().Be("USD");
        product.Sku.Should().Be(sku);
        product.Gtin.Should().Be(gtin);
    }

    [Fact]
    public async Task UpdateProduct_ShouldSucceed_WhenSkuIsNotChanged()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        const string sku = "KEEP-SKU-001";
        const string gtin = "1234567890123";

        Guid productId = await CreateProductAsync(sku, gtin);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // SKU и Gtin — SAME, меняем Description + Price.
        // Pre-check: if (product.Sku != normalizedSku) → false → не запускается.
        // Ловит регрессию: pre-check без if / без p.Id != request.ProductId.
        UpdateProductCommand command = CreateActiveUpdateCommand(
            productId,
            sku,
            gtin,
            description: "Updated description",
            priceAmount: 1299.99m);

        // Act
        Result result = await sender.Send(command);

        // Assert
        result.IsSuccess.Should().BeTrue(
            because: "SKU не изменился — pre-check не должен запускаться. " +
                     "Если упало SkuAlreadyExists — self-exclusion сломан");

        Product product = await GetProductAsync(productId);

        product.Sku.Should().Be(sku);
        product.Gtin.Should().Be(gtin);
        product.Description.Should().Be("Updated description");
        product.Price.Amount.Should().Be(1299.99m);
        product.Status.Should().Be(ProductStatus.Draft);
    }

    [Fact]
    public async Task UpdateProduct_ShouldReturnFailure_WhenCategoryDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("FK-CAT-001", "1234567890123");

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Guid missingCategoryId = Guid.NewGuid();

        UpdateProductCommand command = CreateActiveUpdateCommand(
            productId,
            sku: "FK-CAT-001",
            gtin: "1234567890123",
            categoryId: missingCategoryId);   // ← nonexistent FK

        Result result = await sender.Send(command);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.CategoryNotFound",
            because: "FK violation → IDbConstraintViolationDetector → CategoryNotFound");

        Product product = await GetProductAsync(productId);
        product.CategoryId.Should().Be(_fixture.SeedData.CategoryId);
        product.Status.Should().Be(ProductStatus.Draft);
    }

    [Fact]
    public async Task GetProductsForAdmin_ShouldFilterByStatus_WhenStatusProvided()
    {
        await _fixture.ResetDatabaseAsync();

        // Setup: Apple → Active, Samsung → Discontinued. Draft: Sony + TestAttributes.
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product apple = await db.Products.Include(p => p.Images)
                .SingleAsync(p => p.Sku == "APL-IP16PRO-256");
            apple.Activate();

            Product samsung = await db.Products
                .SingleAsync(p => p.Sku == "SAM-S25ULTRA-512");
            samsung.Discontinue();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null,
                BrandId: null,
                Status: ProductStatus.Draft,
                SearchTerm: null,
                PageIndex: 1,
                PageSize: 10));

        result.TotalCount.Should().Be(2,
            because: "Draft-фильтр → только Sony + TestAttributes; " +
                     "если 4 — status не передаётся в AdminProductFilterSpec");

        result.Items.Should().OnlyContain(x => x.Status == ProductStatus.Draft);
        result.Items.Select(x => x.Sku)
            .Should().BeEquivalentTo("SONY-XPERIA1VII-512", "TEST-ATTR-001");
    }
}
