using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;

namespace eCommerceOnWeb.Backend.WebApi.Contracts.Admin;

public sealed record GetProductsRequest(
    Guid? CategoryId,
    Guid? BrandId,
    ProductStatus? Status,
    string? SearchTerm,
    int PageIndex = 1,
    int PageSize = 10);
