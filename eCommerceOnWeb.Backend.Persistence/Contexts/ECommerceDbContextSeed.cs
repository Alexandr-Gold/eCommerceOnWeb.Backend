using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Persistence.Services.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.Contexts;

public static class ECommerceDbContextSeed
{
    /// <summary>
    /// Справочники (Category, Brand) — идемпотентно.
    /// Нужно в prod (без Category/Brand CreateProduct упадёт на FK)
    /// и в dev.
    /// </summary>
    public static async Task SeedReferenceDataAsync(
        ECommerceDbContext context,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        ILogger logger = loggerFactory.CreateLogger(
            typeof(ECommerceDbContextSeed).FullName!);

        logger.LogInformation("Reference data seeding started.");

        await CategorySeeder.SeedAsync(context, logger, cancellationToken);
        await BrandSeeder.SeedAsync(context, logger, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Reference data seeding completed.");
    }

    /// <summary>
    /// Демо-данные (Product, Image) — ТОЛЬКО dev/staging.
    /// В prod НЕ вызывать: APL-IP16PRO-256 — фейковый товар.
    ///
    /// NB: предполагает, что SeedReferenceDataAsync уже выполнен
    /// (Category/Brand существуют).
    /// </summary>
    public static async Task SeedDemoDataAsync(
        ECommerceDbContext context,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        ILogger logger = loggerFactory.CreateLogger(
            typeof(ECommerceDbContextSeed).FullName!);

        logger.LogInformation("Demo data seeding started.");

        // Первая категория / бренд из reference seed
        Category category = await context.Categories.FirstAsync(cancellationToken);
        Brand brand = await context.Brands.FirstAsync(cancellationToken);

        await ProductSeeder.SeedAsync(
            context, logger, category, brand, cancellationToken);

        await ProductImageSeeder.SeedAsync(
            context, logger, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Demo data seeding completed.");
    }
}
