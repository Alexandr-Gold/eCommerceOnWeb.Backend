using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProductDetails;

// Главное DTO ответа
public record ProductDetailsDto(
Guid Id,
string Name,
string Sku,
decimal PriceAmount,
string PriceCurrency,
int StockQuantity,
string Description,
int WarrantyMonths,
Guid CategoryId,
Guid BrandId,
IReadOnlyCollection<ProductImageDto> Images,
IReadOnlyDictionary<string, object> Attributes
);
