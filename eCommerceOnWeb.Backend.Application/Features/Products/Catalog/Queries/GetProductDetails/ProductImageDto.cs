namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProductDetails;

// DTO картинки с URL
public record ProductImageDto(
 Guid Id,
 string Url,          // Полноценная ссылка (например, https://s3.../photo.jpg)
 string AltText,
 int DisplayOrder,
 bool IsMain
);
