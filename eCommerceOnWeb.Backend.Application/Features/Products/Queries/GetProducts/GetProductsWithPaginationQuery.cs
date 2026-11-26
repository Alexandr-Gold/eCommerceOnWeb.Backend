using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Queries.GetProducts;

public sealed record PaginatedList<T>(
    IReadOnlyCollection<T> Items,
    int PageIndex,
    int TotalPages,
    int TotalCount)
{
    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex < TotalPages;
}

public sealed record ProductDto(
    Guid Id,
    string Name,
    string Sku,
    decimal PriceAmount,
    string PriceCurrency,
    int StockQuantity,
    Guid CategoryId,
    Guid BrandId,
    string? MainImageUrl);

public sealed record GetProductsWithPaginationQuery(
    Guid? CategoryId,
    Guid? BrandId,
    string? SearchTerm,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<PaginatedList<ProductDto>>;