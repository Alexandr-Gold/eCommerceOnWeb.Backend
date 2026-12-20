using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Application.Features.Products.Specifications;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common.Interfaces;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
public sealed class GetProductsForAdminQueryHandler
    : IRequestHandler<GetProductsForAdminQuery, PaginatedResult<AdminProductListDto>>
{
    private readonly IReadRepository<Product> _product;
    private readonly IStorageService _storageService;

    public GetProductsForAdminQueryHandler(
        IReadRepository<Product> product,
        IStorageService storageService)
    {
        _product = product;
        _storageService = storageService;
    }

    public async Task<PaginatedResult<AdminProductListDto>> Handle(
        GetProductsForAdminQuery request,
        CancellationToken cancellationToken)
    {
        // PageIndex / PageSize — int? (null → default). Валидатор пропускает null
        // (When(HasValue)); валидатор ловит явный 0 / -1 / 101.
        int pageIndex = request.PageIndex ?? 1;
        int pageSize = request.PageSize ?? 10;

        // 1. Count — пагинация выключена, Include не нужен (EF Core
        //    strip'ает Include в COUNT-запросах, но spec с isPagingEnabled: false
        //    гарантирует: только Where — никаких Skip/Take/Include).
        AdminProductFilterSpec countSpec = new(
            categoryId: request.CategoryId,
            brandId: request.BrandId,
            status: request.Status,
            searchTerm: request.SearchTerm,
            isPagingEnabled: false);

        int totalCount = await _product.CountAsync(countSpec, cancellationToken);

        // 2. Page — пагинация включена, Include(main image) применится
        AdminProductFilterSpec filterSpec = new(
            categoryId: request.CategoryId,
            brandId: request.BrandId,
            status: request.Status,
            searchTerm: request.SearchTerm,
            pageIndex: pageIndex,
            pageSize: pageSize);

        IReadOnlyList<Product> products = await _product.ListAsync(filterSpec, cancellationToken);

        // 3. Маппинг в AdminProductListDto

        IReadOnlyList<AdminProductListDto> items = products
            .Select(MapToDto)
            .ToList();

        // 4. PaginatedResult — TotalPages / HasPreviousPage / HasNextPage
        //    вычисляются автоматически (см. PaginatedResult<T>).
        return new PaginatedResult<AdminProductListDto>(
            items: items,
            totalCount: totalCount,
            pageNumber: pageIndex,
            pageSize: pageSize);
    }

    /// <summary>
    /// URL главной картинки. null если у товара нет главного изображения —
    /// admin UI покажет placeholder.
    ///
    /// NB: AdminProductFilterSpec применяет Include(p => p.Images.Where(i => i.IsMain))
    /// только при isPagingEnabled: true. Этот handler всегда ListAsync с
    /// default (true) → p.Images содержит 0 или 1 элемент (main).
    ///
    /// Если завтра кто-то вызовет ListAsync с isPagingEnabled: false —
    /// p.Images будет пуст, все URL → null. Не критично для admin list
    /// (placeholder), но помнить.
    /// </summary>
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
