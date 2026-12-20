using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal sealed record TestProductSeedData(
    Guid AppleProductId,
    Guid SamsungProductId,
    Guid SonyProductId,
    Guid TestAttributesProductId);

internal static class TestProductSeeder
{
    public static async Task<TestProductSeedData> SeedAsync(
        ECommerceDbContext context,
        Category electronics,
        Category accessories,
        Brand apple,
        Brand samsung,
        Brand sony,
        CancellationToken cancellationToken = default)
    {
        Product appleProduct = await EnsureProductAsync(
            context,
            "APL-IP16PRO-256",
            () => CreateAppleProduct(electronics.Id, apple.Id),
            cancellationToken);

        Product samsungProduct = await EnsureProductAsync(
            context,
            "SAM-S25ULTRA-512",
            () => CreateSamsungProduct(electronics.Id, samsung.Id),
            cancellationToken);

        Product sonyProduct = await EnsureProductAsync(
            context,
            "SONY-XPERIA1VII-512",
            () => CreateSonyProduct(electronics.Id, sony.Id),
            cancellationToken);

        Product testAttributesProduct = await EnsureProductAsync(
            context,
            "TEST-ATTR-001",
            () => CreateTestAttributesProduct(accessories.Id, apple.Id),
            cancellationToken);

        return new TestProductSeedData(
            AppleProductId: appleProduct.Id,
            SamsungProductId: samsungProduct.Id,
            SonyProductId: sonyProduct.Id,
            TestAttributesProductId: testAttributesProduct.Id);
    }

    private static async Task<Product> EnsureProductAsync(
        ECommerceDbContext context,
        string sku,
        Func<Product> factory,
        CancellationToken cancellationToken)
    {
        // IgnoreQueryFilters: soft-deleted Product остаётся в БД (IsDeleted = true),
        // но HasQueryFilter(p => !p.IsDeleted) скрывает его от обычного запроса.
        // Без IgnoreQueryFilters — FirstOrDefaultAsync вернёт null → попытка
        // вставить дубликат SKU → Npgsql.PostgresException 23505 IX_products_sku.
        // (Soft-delete не удаляет строку, unique index не смотрит на IsDeleted.)
        Product? existing = await context.Products
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                p => p.Sku == sku,
                cancellationToken);

        if (existing is not null)
            return existing;

        Product product = factory();
        context.Products.Add(product);

        return product;
    }

    private static Product CreateAppleProduct(
        Guid categoryId,
        Guid brandId)
    {
        Product product = Product.Create(
            name: "Apple iPhone 16 Pro 256GB",
            sku: "APL-IP16PRO-256",
            gtin: null,
            modelNumber: "A3293",
            price: Money.Create(1499m, "USD"),
            categoryId: categoryId,
            brandId: brandId,
            description: "Флагманский смартфон Apple с OLED-дисплеем.",
            warrantyMonths: 24,
            shippingDimensions: CreateDimensions(),
            initialStock: 15);

        product.SetAttribute("RAM", "8 GB");
        product.SetAttribute("Storage", "256 GB");
        product.SetAttribute("Color", "Desert Titanium");

        product.AddImage(
            "test/products/apple/main.jpg",
            "Apple iPhone 16 Pro Desert",
            0,
            true);

        product.AddImage(
            "test/products/apple/back.jpg",
            "Apple iPhone 16 Pro Back Desert",
            1,
            false);

        return product;
    }

    private static Product CreateSamsungProduct(
        Guid categoryId,
        Guid brandId)
    {
        Product product = Product.Create(
            name: "Samsung Galaxy S25 Ultra 512GB",
            sku: "SAM-S25ULTRA-512",
            gtin: null,
            modelNumber: "SM-S938B",
            price: Money.Create(1299m, "USD"),
            categoryId: categoryId,
            brandId: brandId,
            description: "Флагманский смартфон Samsung Galaxy S25 Ultra.",
            warrantyMonths: 24,
            shippingDimensions: CreateDimensions(),
            initialStock: 20);

        product.SetAttribute("RAM", "12 GB");
        product.SetAttribute("Storage", "512 GB");
        product.SetAttribute("Color", "Titanium Black");

        // Первое изображение автоматически становится главным по инварианту агрегата.
        product.AddImage(
            "test/products/samsung/main.jpg",
            "Samsung Galaxy S25 Ultra Titanium Black",
            0,
            true);

        product.AddImage(
            "test/products/samsung/back.jpg",
            "Samsung Galaxy S25 Ultra Back",
            1,
            false);

        return product;
    }

    private static Product CreateSonyProduct(
        Guid categoryId,
        Guid brandId)
    {
        Product product = Product.Create(
            name: "Sony Xperia 1 VII 512GB",
            sku: "SONY-XPERIA1VII-512",
            gtin: null,
            modelNumber: "SONY-XPERIA1VII",
            price: Money.Create(1399m, "USD"),
            categoryId: categoryId,
            brandId: brandId,
            description: "Sony Xperia 1 VII 512GB.",
            warrantyMonths: 24,
            shippingDimensions: CreateDimensions(),
            initialStock: 10);

        product.SetAttribute("RAM", "12 GB");
        product.SetAttribute("Storage", "512 GB");

        // Первое изображение автоматически становится главным по инварианту агрегата.
        product.AddImage(
            "test/products/sony/gallery.jpg",
            "Sony Xperia 1 VII Side View",
            0,
            false);

        return product;
    }

    private static Product CreateTestAttributesProduct(
        Guid categoryId,
        Guid brandId)
    {
        Product product = Product.Create(
            name: "Test Attributes Smartphone",
            sku: "TEST-ATTR-001",
            gtin: null,
            modelNumber: "TEST-ATTR",
            price: Money.Create(799.99m, "USD"),
            categoryId: categoryId,
            brandId: brandId,
            description: "Test product for attributes.",
            warrantyMonths: 12,
            shippingDimensions: CreateDimensions(),
            initialStock: 5);

        product.SetAttribute("RAM", "8 GB");
        product.SetAttribute("Storage", "128 GB");

        // Первое изображение автоматически становится главным по инварианту агрегата.
        product.AddImage(
            "test/products/test-attributes/gallery.jpg",
            "Test Attributes Smartphone Rear View",
            0,
            false);

        return product;
    }

    private static Dimensions CreateDimensions() =>
        Dimensions.Create(
            widthCm: 8,
            heightCm: 16,
            depthCm: 2,
            weightKg: 0.35m);
}
