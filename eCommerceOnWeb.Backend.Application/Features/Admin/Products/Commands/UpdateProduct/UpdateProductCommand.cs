using eCommerceOnWeb.Backend.Application.Features.Admin.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.UpdateProduct;

/// <summary>
/// Команда обновления карточки товара.
/// Изменение статусных операций (Activate/Deactivate),
/// изображений и публикации выполняется отдельными use case.
/// </summary>
public sealed record UpdateProductCommand(
    Guid ProductId,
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
    IReadOnlyCollection<ProductAttributeDto> Attributes
) : IRequest<Result>;
