using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Common;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;

public sealed class GetProductsWithPaginationQueryHandler
    : IRequestHandler<GetProductsWithPaginationQuery, PaginatedResult<ProductDto>>
{
    private readonly IECommerceDbContext _context;
    private readonly IStorageService _storageService;
    private readonly ILogger<GetProductsWithPaginationQueryHandler> _logger;

    public GetProductsWithPaginationQueryHandler(
        IECommerceDbContext context,
        IStorageService storageService,
        ILogger<GetProductsWithPaginationQueryHandler> logger)
    {
        _context = context;
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<PaginatedResult<ProductDto>> Handle(
        GetProductsWithPaginationQuery request,
        CancellationToken cancellationToken)
    {
        int pageIndex = request.PageIndex ?? 1;
        int pageSize = request.PageSize ?? 10;

        _logger.LogInformation(
            "Catalog query: Attributes={AttributesCount}, CategoryId={CategoryId}, " +
            "BrandId={BrandId}, SearchTerm={SearchTerm}",
            request.Attributes?.Count ?? -1,
            request.CategoryId, request.BrandId, request.SearchTerm);

        // 1. FromSqlInterpolated — ПЕРВЫМ, на query root (DbSet<Product>).
        DbSet<Product> productSet = _context.Products;
        IQueryable<Product> query = productSet;

        if (request.Attributes is { Count: > 0 })
            query = productSet.WhereAttributesContain(request.Attributes);

        // 2. Остальные фильтры — после FromSql.
        query = query
            .AsNoTracking()
            .Where(p => p.Status == ProductStatus.Active);

        if (request.CategoryId is { } categoryId && categoryId != Guid.Empty)
            query = query.Where(p => p.CategoryId == categoryId);

        if (request.BrandId is { } brandId && brandId != Guid.Empty)
            query = query.Where(p => p.BrandId == brandId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            string search = request.SearchTerm.Trim();
            query = query.Where(p =>
                EF.Functions.ILike(p.Name, $"%{search}%") ||
                EF.Functions.ILike(p.Sku, $"%{search}%"));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        IReadOnlyList<Product> products = await query
            .Include(p => p.Images)                      // OwnsMany не AutoInclude
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)                           // стабильная пагинация
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        IReadOnlyList<ProductDto> productDtos = products
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Sku,
                p.Price.Amount,
                p.Price.Currency,
                p.StockQuantity,
                p.CategoryId,
                p.BrandId,
                GetMainImageUrl(p)))
            .ToList();

        return new PaginatedResult<ProductDto>(
            items: productDtos,
            totalCount: totalCount,
            pageNumber: pageIndex,
            pageSize: pageSize);
    }

    private string? GetMainImageUrl(Product product)
    {
        string? storageKey = product.Images
            .FirstOrDefault(i => i.IsMain)?
            .StorageKey;

        return storageKey is null
            ? null
            : _storageService.GetPublicUrl(storageKey);
    }
}
