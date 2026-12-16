using eCommerceOnWeb.Backend.Application.Common.Pagination;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;

public sealed record GetProductsWithPaginationQuery(
    Guid? CategoryId,
    Guid? BrandId,
    string? SearchTerm,
    int? PageIndex = null,
    int? PageSize = null)
    : IRequest<PaginatedResult<ProductDto>>;

