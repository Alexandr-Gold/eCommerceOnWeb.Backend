using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Persistence.Services.Seed;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.Contexts;

public static class ECommerceDbContextSeed
{
    /// <summary>
    /// Демо-данные (Category, Brand, Product, Image) — ТОЛЬКО dev/staging.
    ///
    /// В prod НЕ вызывается: категории, бренды и товары создаются
    /// контент-менеджером через Admin API
    /// (POST /api/admin/categories, POST /api/admin/brands,
    ///  POST /api/catalog/products) или импортом из 1С / ERP.
    ///
    /// APL-IP16PRO-256 — фейковый товар; Smartphones / Apple — demo-справочники.
    /// </summary>
    public static async Task SeedDemoDataAsync(
        ECommerceDbContext context,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        ILogger logger = loggerFactory.CreateLogger(
            typeof(ECommerceDbContextSeed).FullName!);

        logger.LogInformation("Demo data seeding started.");

        // Demo-справочники — только dev.
        Category category = await CategorySeeder.SeedAsync(
            context, logger, cancellationToken);
        Brand brand = await BrandSeeder.SeedAsync(
            context, logger, cancellationToken);

        await ProductSeeder.SeedAsync(
            context, logger, category, brand, cancellationToken);

        await ProductImageSeeder.SeedAsync(
            context, logger, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Demo data seeding completed.");
    }
}
