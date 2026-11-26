using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Models;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
internal sealed class TestStorageService : IStorageService
{
    public string GetPublicUrl(string storageKey)
        => $"https://test.local/{storageKey}";

    public string GenerateStorageKey(string fileName, string folder = "products")
        => $"{folder}/{Guid.NewGuid():N}-{fileName}";

    public Task<StorageUploadResult> UploadAsync(Stream content, string fileName, string? contentType, string folder = "products", CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
