using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.Services.Seed;

public static class ProductSeeder
{
    public static async Task SeedAsync(
        ECommerceDbContext context,
        ILogger logger,
        Category category,
        Brand brand,
        CancellationToken cancellationToken = default)
    {
        const string sku = "APL-IP16PRO-256";

        // IgnoreQueryFilters: Product — ISoftDeletable, HasQueryFilter(!IsDeleted)
        // отсекает soft-deleted. Без — AnyAsync вернёт false → Product.Create
        // с тем же SKU → SaveChanges → IX_products_sku unique violation
        // (unique index не смотрит на IsDeleted) → seed падает при restart.
        if (await context.Products
            .IgnoreQueryFilters()
            .AnyAsync(p => p.Sku == sku, cancellationToken))
        {
            logger.LogInformation(
                "Product with SKU {Sku} already exists (including soft-deleted). Skipped.",
                sku);

            return;
        }

        Product iphone = Product.Create(
            name: "Apple iPhone 16 Pro 256GB",
            sku: sku,
            gtin: null,   // ← было "1234567890123" (невалидный EAN-13 — сломается
                          //    при будущей checksum-валидации в NormalizeGtin).
                          //    Demo-товар — штрихкод не нужен.
            modelNumber: "A3293",
            price: Money.Create(1499m, "USD"),
            categoryId: category.Id,
            brandId: brand.Id,
            description: "Флагманский смартфон Apple с OLED-дисплеем.",
            warrantyMonths: 24,
            shippingDimensions: Dimensions.Create(
                widthCm: 8,
                heightCm: 16,
                depthCm: 2,
                weightKg: 0.35m),
            initialStock: 15);

        // Характеристики товара
        iphone.SetAttribute("Display", "6.3-inch Super Retina XDR OLED");
        iphone.SetAttribute("Processor", "Apple A18 Pro");
        iphone.SetAttribute("RAM", "8 GB");
        iphone.SetAttribute("Storage", "256 GB");
        iphone.SetAttribute("Color", "Desert Titanium");
        iphone.SetAttribute("OperatingSystem", "iOS 26");
        iphone.SetAttribute("Connectivity", "5G");
        iphone.SetAttribute("WaterResistance", "IP68");

        context.Products.Add(iphone);

        logger.LogInformation(
            "Product {Sku} added to seed.",
            sku);
    }
}
