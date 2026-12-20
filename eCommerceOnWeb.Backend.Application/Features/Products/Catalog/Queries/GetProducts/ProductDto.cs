namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;
public sealed record ProductDto(
    Guid Id,
    string Name,
    string Sku,
    decimal PriceAmount,
    string PriceCurrency,
    int StockQuantity,
    Guid CategoryId,
    Guid BrandId,
    string? MainImageUrl);
