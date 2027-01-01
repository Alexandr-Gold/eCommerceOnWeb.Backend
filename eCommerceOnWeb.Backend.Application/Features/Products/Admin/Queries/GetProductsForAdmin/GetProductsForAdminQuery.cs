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
    int? PageIndex = null,
    int? PageSize = null,
    Dictionary<string, string>? Attributes = null)   // ← NEW (default null)
    : IRequest<PaginatedResult<AdminProductListDto>>;
