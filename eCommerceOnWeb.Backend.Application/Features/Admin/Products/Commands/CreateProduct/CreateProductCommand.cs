using eCommerceOnWeb.Backend.Application.Features.Admin.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.CreateProduct;

/// <summary>
/// Команда для создания карточки товара электроники
/// с поддержкой дополнительных атрибутов товара, хранящихся в JSONB.
/// </summary>
public sealed record CreateProductCommand(
    string Name,
    string Description,
    string Sku,
    string? Gtin,
    string ModelNumber,
    decimal PriceAmount,
    string PriceCurrency,
    Guid CategoryId,
    Guid BrandId,
    int WarrantyMonths,
    decimal DimWidthCm,
    decimal DimHeightCm,
    decimal DimDepthCm,
    decimal DimWeightKg,
    int InitialStock,
    IReadOnlyCollection<ProductAttributeDto> Attributes)
  : IRequest<Result<Guid>>;

