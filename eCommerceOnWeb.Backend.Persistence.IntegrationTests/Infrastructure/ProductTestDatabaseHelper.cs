using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal static class ProductTestDatabaseHelper
{
    public static async Task SetActiveAsync(
    ECommerceDbContext context,
    params string[] productSkus)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(productSkus);

        if (productSkus.Length == 0)
        {
            throw new ArgumentException(
                "At least one product SKU must be provided.",
                nameof(productSkus));
        }

        string[] normalizedSkus = productSkus
            .Select(s => s.Trim().ToUpperInvariant())
            .ToArray();

        List<Product> products = await context.Products
            .Where(p => normalizedSkus.Contains(p.Sku))
            .ToListAsync();

        string[] missingSkus = normalizedSkus
            .Except(products.Select(p => p.Sku))
            .ToArray();

        if (missingSkus.Length > 0)
        {
            throw new InvalidOperationException(
                $"Products not found: {string.Join(", ", missingSkus)}");
        }

        foreach (Product product in products)
        {
            if (product.Status == ProductStatus.Active)
                continue;

            TryActivate(product);
        }

        await context.SaveChangesAsync();
    }

    public static async Task SetAllActiveAsync(ECommerceDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        List<Product> products = await context.Products.ToListAsync();

        if (products.Count == 0)
        {
            throw new InvalidOperationException("No products found in the test database.");
        }

        foreach (Product product in products)
        {
            if (product.Status == ProductStatus.Active)
                continue;

            TryActivate(product);
        }

        await context.SaveChangesAsync();
    }

    private static void TryActivate(Product product)
    {
        try
        {
            product.Activate();
        }
        catch (DomainException ex)
        {
            throw new InvalidOperationException(
                $"Failed to activate product '{product.Sku}': {ex.Message}",
                ex);
        }
    }

}
