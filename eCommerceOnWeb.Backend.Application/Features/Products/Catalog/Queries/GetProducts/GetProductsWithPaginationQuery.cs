using eCommerceOnWeb.Backend.Application.Common.Pagination;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;

public sealed class GetProductsWithPaginationQuery
    : IRequest<PaginatedResult<ProductDto>>
{
    public Guid? CategoryId { get; set; }
    public Guid? BrandId { get; set; }
    public string? SearchTerm { get; set; }
    public int? PageIndex { get; set; }
    public int? PageSize { get; set; }
    public Dictionary<string, string>? Attributes { get; set; }
}
