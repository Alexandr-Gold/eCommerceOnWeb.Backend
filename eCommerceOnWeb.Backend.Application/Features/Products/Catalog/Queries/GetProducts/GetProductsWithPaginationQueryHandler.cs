using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Specifications;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common.Interfaces;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;

public sealed class GetProductsWithPaginationQueryHandler
    : IRequestHandler<GetProductsWithPaginationQuery, PaginatedResult<ProductDto>>
{
    private readonly IReadRepository<Product> _product;
    private readonly IStorageService _storageService;

    public GetProductsWithPaginationQueryHandler(
        IReadRepository<Product> product,
        IStorageService storageService)
    {
        _product = product;
        _storageService = storageService;
    }

    public async Task<PaginatedResult<ProductDto>> Handle(
        GetProductsWithPaginationQuery request,
        CancellationToken cancellationToken)
    {
        // int? → int: null → default (1 / 10). Валидатор ловит явный 0 / -1 / 101.
        int pageIndex = request.PageIndex ?? 1;
        int pageSize = request.PageSize ?? 10;

        // 1. Count — пагинация выключена
        ProductFilterSpec countSpec = new(
            categoryId: request.CategoryId,
            brandId: request.BrandId,
            searchTerm: request.SearchTerm,
            isPagingEnabled: false);

        int totalCount = await _product.CountAsync(countSpec, cancellationToken);

        // 2. Page — pageIndex / pageSize (нормализованные)
        ProductFilterSpec filterSpec = new(
            categoryId: request.CategoryId,
            brandId: request.BrandId,
            searchTerm: request.SearchTerm,
            pageIndex: pageIndex,
            pageSize: pageSize);

        IReadOnlyList<Product> products =
            await _product.ListAsync(filterSpec, cancellationToken);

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

        // 3. PaginatedResult — TotalPages / HasPreviousPage / HasNextPage
        //    вычисляются автоматически.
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
