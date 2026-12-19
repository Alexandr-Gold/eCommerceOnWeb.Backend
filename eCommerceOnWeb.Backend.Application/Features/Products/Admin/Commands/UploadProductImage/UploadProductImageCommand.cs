using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
/// <summary>
/// Multipart upload: файл → S3 (IStorageService.UploadAsync) → Product.AddImage.
/// В отличие от AddProductImageCommand — принимает Stream (не готовый StorageKey).
/// </summary>
public sealed record UploadProductImageCommand(
    Guid ProductId,
    Stream Content,
    string FileName,
    string? ContentType,
    string AltText,
    int DisplayOrder,
    bool IsMain) : IRequest<Result<Guid>>;
