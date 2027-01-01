using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Common;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;

public sealed class GetProductsForAdminQueryHandler
    : IRequestHandler<GetProductsForAdminQuery, PaginatedResult<AdminProductListDto>>
{
    private readonly IECommerceDbContext _context;
    private readonly IStorageService _storageService;

    public GetProductsForAdminQueryHandler(
        IECommerceDbContext context,
        IStorageService storageService)
    {
        _context = context;
        _storageService = storageService;
    }

    public async Task<PaginatedResult<AdminProductListDto>> Handle(
        GetProductsForAdminQuery request,
        CancellationToken cancellationToken)
    {
        int pageIndex = request.PageIndex ?? 1;
        int pageSize = request.PageSize ?? 10;

        // 1. FromSqlInterpolated — ПЕРВЫМ, на query root (DbSet<Product>).
        DbSet<Product> productSet = _context.Products;
        IQueryable<Product> query = productSet;

        if (request.Attributes is { Count: > 0 })
            query = productSet.WhereAttributesContain(request.Attributes);

        // 2. Admin: IgnoreQueryFilters — Draft/Active/Inactive/Discontinued
        //    + soft-deleted.
        query = query
            .IgnoreQueryFilters()
            .AsNoTracking();

        if (request.Status is { } status)
            query = query.Where(p => p.Status == status);

        if (request.CategoryId is { } categoryId && categoryId != Guid.Empty)
            query = query.Where(p => p.CategoryId == categoryId);

        if (request.BrandId is { } brandId && brandId != Guid.Empty)
            query = query.Where(p => p.BrandId == brandId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            string search = request.SearchTerm.Trim();
            query = query.Where(p =>
                EF.Functions.ILike(p.Name, $"%{search}%") ||
                EF.Functions.ILike(p.Sku, $"%{search}%") ||
                EF.Functions.ILike(p.ModelNumber, $"%{search}%") ||
                (p.Gtin != null && EF.Functions.ILike(p.Gtin, $"%{search}%")));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        IReadOnlyList<Product> products = await query
            .Include(p => p.Images.Where(i => i.IsMain))   // только главная
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        IReadOnlyList<AdminProductListDto> items = products
            .Select(MapToDto)
            .ToList();

        return new PaginatedResult<AdminProductListDto>(
            items: items,
            totalCount: totalCount,
            pageNumber: pageIndex,
            pageSize: pageSize);
    }

    private string? GetMainImageUrl(Product product)
    {
        ProductImage? mainImage = product.Images.FirstOrDefault(i => i.IsMain);
        return mainImage is null
            ? null
            : _storageService.GetPublicUrl(mainImage.StorageKey);
    }

    private AdminProductListDto MapToDto(Product product)
    {
        return new AdminProductListDto(
            product.Id,
            product.Name,
            product.Sku,
            product.Gtin,
            product.Price.Amount,
            product.Price.Currency,
            product.StockQuantity,
            product.CategoryId,
            product.BrandId,
            product.Status,
            product.IsDeleted,
            GetMainImageUrl(product));
    }
}
