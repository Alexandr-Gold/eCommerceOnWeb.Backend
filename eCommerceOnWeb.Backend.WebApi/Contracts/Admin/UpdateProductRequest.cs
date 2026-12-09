using eCommerceOnWeb.Backend.Application.Features.Admin.Products.DTOs;

namespace eCommerceOnWeb.Backend.WebApi.Contracts.Admin;

/// <summary>
/// HTTP request для обновления товара.
///
/// ProductId не включён в контракт.
/// Идентификатор товара передаётся только в route:
/// PUT /api/admin/products/{id}.
/// </summary>
public sealed record UpdateProductRequest(
    string Name,
    string Description,
    string Sku,
    string? Gtin,
    string ModelNumber,
    Guid CategoryId,
    Guid BrandId,
    decimal PriceAmount,
    string PriceCurrency,
    int WarrantyMonths,
    decimal DimWidthCm,
    decimal DimHeightCm,
    decimal DimDepthCm,
    decimal DimWeightKg,
    IReadOnlyCollection<ProductAttributeDto> Attributes);
