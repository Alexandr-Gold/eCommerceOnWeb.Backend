using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;

namespace eCommerceOnWeb.Backend.Application.Features.Products.DTOs;

public sealed record AdminProductEditDto(
    Guid Id,
    string Name,
    string Description,
    string Sku,
    string? Gtin,
    string ModelNumber,
    ProductStatus Status,
    bool IsDeleted,
    decimal PriceAmount,
    string PriceCurrency,
    int StockQuantity,
    int WarrantyMonths,
    decimal DimWidthCm,
    decimal DimHeightCm,
    decimal DimDepthCm,
    decimal DimWeightKg,
    Guid CategoryId,
    Guid BrandId,
    IReadOnlyCollection<ProductAttributeDto> Attributes,
    string? MainImageUrl);
