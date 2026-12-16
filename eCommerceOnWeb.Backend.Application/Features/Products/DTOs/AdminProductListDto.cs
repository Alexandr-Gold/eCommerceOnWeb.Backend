using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;

namespace eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
public sealed record AdminProductListDto(
    Guid Id,
    string Name,
    string Sku,
    string? Gtin,
    decimal PriceAmount,
    string PriceCurrency,
    int StockQuantity,
    Guid CategoryId,
    Guid BrandId,
    ProductStatus Status,
    bool IsDeleted,
    string? MainImageUrl
);
