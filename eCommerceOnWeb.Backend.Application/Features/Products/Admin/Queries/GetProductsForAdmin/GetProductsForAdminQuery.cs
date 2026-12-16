using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
public sealed record GetProductsForAdminQuery(
    Guid? CategoryId,
    Guid? BrandId,
    ProductStatus? Status,
    string? SearchTerm,
    int? PageIndex = null,       // ← было int PageIndex = 1
    int? PageSize = null)
    : IRequest<PaginatedResult<AdminProductListDto>>;
