using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Models;
using System.Collections.Concurrent;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal sealed class TestStorageService : IStorageService
{
    // In-memory «бакет»: ключ → факт загрузки.
    // ConcurrentDictionary — на случай параллельных тестов;
    // value — dummy byte, можно было бы HashSet под lock.
    private readonly ConcurrentDictionary<string, byte> _objects = new();

    public string GetPublicUrl(string storageKey)
        => $"https://test.local/{storageKey}";

    public string GenerateStorageKey(string fileName, string folder = "products")
        => $"{folder}/{Guid.NewGuid():N}-{fileName}";

    public Task<StorageUploadResult> UploadAsync(
        Stream content,
        string fileName,
        string? contentType,
        string folder = "products",
        CancellationToken cancellationToken = default)
    {
        // No-op: S3 не запущен в интеграционных тестах.
        // Ключ генерируется (как в реальном GarageStorageService),
        // URL строится по тестовому base.
        string storageKey = GenerateStorageKey(fileName, folder);

        // Запоминаем ключ, чтобы ExistsAsync/DeleteAsync работали как в реальном S3.
        _objects[storageKey] = 0;

        return Task.FromResult(new StorageUploadResult(
            StorageKey: storageKey,
            PublicUrl: GetPublicUrl(storageKey)));
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        // Идемпотентно, как S3 DeleteObject: отсутствие ключа — не ошибка.
        _objects.TryRemove(storageKey.TrimStart('/'), out _);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_objects.ContainsKey(storageKey.TrimStart('/')));

    // --- Вспомогательные методы для тестов ---

    /// <summary>
    /// Очищает «бакет» между тестами. Вызывать из
    /// <see cref="PostgresTestDatabaseFixture.ResetDatabaseAsync"/>
    /// (или из IAsyncLifetime.InitializeAsync фикстуры), иначе ключи
    /// накапливаются через все тесты при singleton-регистрации.
    /// </summary>
    public void Clear() => _objects.Clear();

    /// <summary>
    /// Количество объектов в «бакете». Удобно для ассертов вида
    /// «orphan не остался»: <c>_fixture.StorageService.Count.Should().Be(0)</c>.
    /// </summary>
    public int Count => _objects.Count;

    /// <summary>
    /// Снимок ключей для отладки/ассертов вида «ключ X присутствует/отсутствует».
    /// </summary>
    public IReadOnlyCollection<string> UploadedKeys => _objects.Keys.ToArray();
}
