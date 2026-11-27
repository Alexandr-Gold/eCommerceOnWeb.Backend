using Ardalis.Specification;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Specifications;

public sealed class ProductFilterSpec : Specification<Product>
{
    public ProductFilterSpec(
        Guid? categoryId,
        Guid? brandId,
        string? searchTerm,
        int pageIndex = 1,
        int pageSize = 10,
        bool isPagingEnabled = true)
    {
        Query.AsNoTracking();

        // Только витринные товары. Пока с ProductStatus.Draft
        //Query.Where(p => p.Status == ProductStatus.Active);

        if (categoryId.HasValue && categoryId != Guid.Empty)
        {
            Query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (brandId.HasValue && brandId != Guid.Empty)
        {
            Query.Where(p => p.BrandId == brandId.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string search = searchTerm.Trim();

            Query.Where(p =>
                EF.Functions.ILike(p.Name, $"%{search}%") ||
                EF.Functions.ILike(p.Sku, $"%{search}%"));
        }

        Query.Include(p => p.Images);

        Query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id);

        if (isPagingEnabled)
        {
            Query
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize);
        }
    }
}