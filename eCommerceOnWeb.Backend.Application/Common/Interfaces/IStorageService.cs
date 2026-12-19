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

    /// <summary>
    /// Удаляет объект из хранилища. Идемпотентно: если объекта нет — не бросает.
    /// Используется для очистки orphan-файлов при откате операции после
    /// <see cref="UploadAsync"/>.
    /// </summary>
    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Проверяет существование объекта в хранилище.
    /// </summary>
    Task<bool> ExistsAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}
