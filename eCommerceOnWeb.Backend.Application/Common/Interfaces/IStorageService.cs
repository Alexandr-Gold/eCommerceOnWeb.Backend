using eCommerceOnWeb.Backend.Application.Common.Models;

namespace eCommerceOnWeb.Backend.Application.Common.Interfaces;

public interface IStorageService
{
    Task<StorageUploadResult> UploadAsync(
        Stream content,
        string fileName,
        string? contentType,
        string folder = "products",
        CancellationToken cancellationToken = default);

    string GetPublicUrl(string storageKey);

    string GenerateStorageKey(string fileName, string folder = "products");
}
