using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.AddProductImage;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.CreateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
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
public sealed class AddProductImageCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public AddProductImageCommandHandlerTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task AddProductImage_ShouldPersistImage_WhenProductExists()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("IMAGE-SKU-001");

        const string storageKey = "products/test-main-image.jpg";
        const string altText = "Main product image";

        Guid imageId = await AddImageAsync(
            productId,
            storageKey,
            altText,
            displayOrder: 0,
            isMain: true);

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Product product = await context.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        product.Images.Should().ContainSingle();

        ProductImage image = product.Images.Single();

        image.Id.Should().Be(imageId);
        image.StorageKey.Should().Be(storageKey);
        image.AltText.Should().Be(altText);
        image.DisplayOrder.Should().Be(0);
        image.IsMain.Should().BeTrue();
    }

    [Fact]
    public async Task AddProductImage_ShouldReturnFailure_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        ECommerceDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        int productsBefore = await dbContext.Products.CountAsync();

        Guid missingProductId = Guid.NewGuid();

        AddProductImageCommand command = new AddProductImageCommand(
            missingProductId,
            "products/missing-product-image.jpg",
            "Missing product image",
            0,
            true);

        Result<Guid> result = await sender.Send(command);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");

        int productsAfter = await dbContext.Products.CountAsync();

        productsAfter.Should().Be(productsBefore);

        (await dbContext.Products.AnyAsync(
            p => p.Id == missingProductId)).Should().BeFalse();
    }

    [Fact]
    public async Task AddProductImage_ShouldResetPreviousMainImage_WhenNewImageIsMain()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("IMAGE-SKU-002");

        Guid firstImageId = await AddImageAsync(
            productId,
            "products/first-image.jpg",
            "First image",
            displayOrder: 0,
            isMain: true);

        Guid secondImageId = await AddImageAsync(
            productId,
            "products/second-image.jpg",
            "Second image",
            displayOrder: 1,
            isMain: true);

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Product product = await context.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        product.Images.Should().HaveCount(2);

        ProductImage firstImage = product.Images.Single(i => i.Id == firstImageId);
        ProductImage secondImage = product.Images.Single(i => i.Id == secondImageId);

        firstImage.IsMain.Should().BeFalse();
        secondImage.IsMain.Should().BeTrue();
        product.Images.Count(i => i.IsMain).Should().Be(1);
    }

    [Fact]
    public async Task AddProductImage_ShouldPersistOnlyOneRow_WhenTwoRequestsUseSameStorageKeyConcurrently()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("IMAGE-SKU-003");

        await using AsyncServiceScope scope1 = _fixture.ServiceProvider.CreateAsyncScope();
        await using AsyncServiceScope scope2 = _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender1 = scope1.ServiceProvider.GetRequiredService<ISender>();
        ISender sender2 = scope2.ServiceProvider.GetRequiredService<ISender>();

        SaveChangesTestBarrier barrier = scope1.ServiceProvider.GetRequiredService<SaveChangesTestBarrier>();

        const string storageKeyLower = "products/race-image.webp";
        const string storageKeyUpper = "PRODUCTS/RACE-IMAGE.WEBP";

        barrier.Arm(participantCount: 2);

        try
        {
            Task<Result<Guid>> task1 = sender1.Send(
                new AddProductImageCommand(
                    productId,
                    storageKeyLower,
                    "Race image 1",
                    0,
                    true));

            Task<Result<Guid>> task2 = sender2.Send(
                new AddProductImageCommand(
                    productId,
                    storageKeyUpper,
                    "Race image 2",
                    0,
                    true));

            Result<Guid>[] results = await Task.WhenAll(task1, task2);

            results.Count(x => x.IsSuccess).Should().Be(1);
            results.Count(x => x.IsFailure).Should().Be(1);

            results.Single(x => x.IsFailure)
                .Error.Code.Should()
                .Be("Products.ImageAlreadyExists");
        }
        finally
        {
            barrier.Disarm();
        }

        await using AsyncServiceScope verifyScope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyContext = verifyScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Product product = await verifyContext.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        product.Images.Should().ContainSingle();

        product.Images.Single().StorageKey
            .Should()
            .Match(s => s.Equals(storageKeyLower, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AddProductImage_ShouldPersistDisplayOrder_AfterMultipleAdds()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("IMG-SORT-001");

        await AddImageAsync(productId, "products/c.webp", "C", displayOrder: 3);
        await AddImageAsync(productId, "products/a.webp", "A", displayOrder: 1);
        await AddImageAsync(productId, "products/b.webp", "B", displayOrder: 2);

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Product product = await db.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        product.Images
            .Select(i => new { i.StorageKey, i.DisplayOrder })
            .Should()
            .BeEquivalentTo(
            [
                new { StorageKey = "products/c.webp", DisplayOrder = 3 },
            new { StorageKey = "products/a.webp", DisplayOrder = 1 },
            new { StorageKey = "products/b.webp", DisplayOrder = 2 }
            ]);
    }

    [Fact]
    public async Task AddProductImage_ShouldSetAsMain_WhenFirstImageAndIsMainFalse()
    {
        await _fixture.ResetDatabaseAsync();
        Guid productId = await CreateProductAsync("IMG-FIRST-001");

        // IsMain = false, но count == 0 → должно стать main
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Result<Guid> result = await sender.Send(new AddProductImageCommand(
            productId, "products/first.webp", "First", 0, IsMain: false));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db = verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        // FIX: ProductImage — owned entity (OwnsMany). Доступ только через
        // owning aggregate (Product.Images), а не db.Set<ProductImage>().
        Product product = await db.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        ProductImage image = product.Images.Single(i => i.Id == result.Value);

        image.IsMain.Should().BeTrue(
            "первая картинка автоматически становится main (инвариант галереи)");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddProductImage_ShouldThrowValidationException_WhenStorageKeyEmpty(string key)
    {
        await _fixture.ResetDatabaseAsync();
        Guid productId = await CreateProductAsync("IMG-VAL-001");

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Func<Task<Result<Guid>>> act = async () => await sender.Send(new AddProductImageCommand(
            productId, key, "Alt", 0, false));

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task AddProductImage_ShouldReturnDeleted_WhenProductIsSoftDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("IMG-DELETED-001", initialStock: 0);


        await using (AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product product = await db.Products.SingleAsync(p => p.Id == productId);

            product.Delete();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope actScope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = actScope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(new AddProductImageCommand(
            productId,
            "products/deleted-product-image.webp",
            "Image for soft-deleted product",
            DisplayOrder: 0,
            IsMain: false));

        // Ожидаем 422 Products.Deleted — симметрия с UploadProductImageCommandHandler.
        // Код приходит из ProductErrors.FromDomainException(ex) — см. проверку ниже.
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.Deleted");

        // Изображение не добавилось.
        await using AsyncServiceScope verifyScope = _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        // IgnoreQueryFilters нужен, чтобы увидеть soft-deleted продукт в проверке.
        Product? reloaded = await verifyDb.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleOrDefaultAsync(p => p.Id == productId);

        reloaded.Should().NotBeNull();
        reloaded!.Images.Should().BeEmpty();
    }

    private async Task<Guid> CreateProductAsync(
        string sku,
        int initialStock = 10)
    {
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        CreateProductCommand command = new(
            Name: "Test Electronics Product",
            Description: "Product for image integration tests",
            Sku: sku,
            Gtin: null,
            ModelNumber: "IMAGE-TEST-001",
            PriceAmount: 999.99m,
            PriceCurrency: "USD",
            CategoryId: _fixture.SeedData.CategoryId,
            BrandId: _fixture.SeedData.BrandId,
            WarrantyMonths: 12,
            DimWidthCm: 10m,
            DimHeightCm: 20m,
            DimDepthCm: 5m,
            DimWeightKg: 1.5m,
            InitialStock: initialStock,
            Attributes: Array.Empty<ProductAttributeDto>());

        Result<Guid> result = await sender.Send(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        return result.Value;
    }

    private async Task<Guid> AddImageAsync(
        Guid productId,
        string storageKey,
        string altText,
        int displayOrder,
        bool isMain = false)
    {
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(
            new AddProductImageCommand(
                productId,
                storageKey,
                altText,
                displayOrder,
                isMain));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        return result.Value;
    }
}
