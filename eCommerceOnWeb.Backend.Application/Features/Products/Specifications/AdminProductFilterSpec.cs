using Ardalis.Specification;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Specifications;
public sealed class AdminProductFilterSpec : Specification<Product>
{
    public AdminProductFilterSpec(
        Guid? categoryId,
        Guid? brandId,
        ProductStatus? status,
        string? searchTerm,
        int pageIndex = 1,
        int pageSize = 10,
        bool isPagingEnabled = true)
    {
        // Admin должен видеть:
        // Draft / Active / Inactive / Discontinued
        // и soft deleted товары.
        Query.IgnoreQueryFilters();

        // Только чтение
        Query.AsNoTracking();

        if (status.HasValue)
            Query.Where(p => p.Status == status.Value);

        if (categoryId.HasValue && categoryId.Value != Guid.Empty)
        {
            Query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (brandId.HasValue && brandId.Value != Guid.Empty)
        {
            Query.Where(p => p.BrandId == brandId.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string search = searchTerm.Trim();

            Query.Where(p =>
                EF.Functions.ILike(p.Name, $"%{search}%") ||
                EF.Functions.ILike(p.Sku, $"%{search}%") ||
                EF.Functions.ILike(p.ModelNumber, $"%{search}%") ||
                p.Gtin != null && EF.Functions.ILike(p.Gtin, $"%{search}%"));
        }

        // Для списка админа нужна только главная картинка
        if (isPagingEnabled)
        {
            Query.Include(p =>
                p.Images
                    .Where(i => i.IsMain));
        }

        // Стабильный порядок для пагинации
        Query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id);

        if (isPagingEnabled)
        {
            Query
                .Skip((pageIndex - 1) * pageSize).Take(pageSize);
        }
    }
}
