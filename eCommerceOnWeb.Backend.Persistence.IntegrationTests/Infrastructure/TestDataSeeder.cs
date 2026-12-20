using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal static class TestDataSeeder
{
    public static async Task<TestSeedData> SeedAsync(
        ECommerceDbContext context,
        CancellationToken cancellationToken = default)
    {
        Category electronics = await EnsureCategoryAsync(
            context, "Electronics", "electronics", cancellationToken);

        Category accessories = await EnsureCategoryAsync(
            context, "Accessories", "accessories", cancellationToken);

        Brand apple = await EnsureBrandAsync(
            context, "Apple", "apple", cancellationToken);

        Brand samsung = await EnsureBrandAsync(
            context, "Samsung", "samsung", cancellationToken);

        Brand sony = await EnsureBrandAsync(
            context, "Sony", "sony", cancellationToken);

        TestProductSeedData products = await TestProductSeeder.SeedAsync(
            context,
            electronics,
            accessories,
            apple,
            samsung,
            sony,
            cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return new TestSeedData(
            CategoryId: electronics.Id,
            BrandId: apple.Id,
            OtherCategoryId: accessories.Id,
            SamsungBrandId: samsung.Id,
            SonyBrandId: sony.Id,
            AppleProductId: products.AppleProductId,
            SamsungProductId: products.SamsungProductId,
            SonyProductId: products.SonyProductId,
            TestAttributesProductId: products.TestAttributesProductId);
    }

    private static async Task<Category> EnsureCategoryAsync(
        ECommerceDbContext context,
        string name,
        string slug,
        CancellationToken cancellationToken)
    {
        Category? existing = await context.Categories
            .FirstOrDefaultAsync(
                x => x.Slug == slug,
                cancellationToken);

        if (existing is not null)
            return existing;

        Category category = Category.Create(name, slug);

        context.Categories.Add(category);

        return category;
    }

    private static async Task<Brand> EnsureBrandAsync(
        ECommerceDbContext context,
        string name,
        string slug,
        CancellationToken cancellationToken)
    {
        Brand? existing = await context.Brands
            .FirstOrDefaultAsync(
                x => x.Slug == slug,
                cancellationToken);

        if (existing is not null)
            return existing;

        Brand brand = Brand.Create(name, slug);

        context.Brands.Add(brand);

        return brand;
    }
}
