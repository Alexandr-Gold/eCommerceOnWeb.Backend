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

    // Счётчик попыток UploadAsync — для регрессионных тестов вида
    // «UploadAsync не должен вызываться» (UploadAttempts == 0).
    private int _uploadAttempts;

    // Сигнал «UploadAsync завершился» — для интеграционных тестов,
    // которым нужно дождаться, пока файл физически попадёт в «бакет»
    // (например, тест отмены SaveChangesAsync — см.
    // Upload_ShouldDeleteOrphanFromStorage_WhenSaveChangesIsCancelled).
    private TaskCompletionSource _uploadCompleted =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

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
        Interlocked.Increment(ref _uploadAttempts);

        string storageKey = GenerateStorageKey(fileName, folder);

        // Запоминаем ключ, чтобы ExistsAsync/DeleteAsync работали как в реальном S3.
        _objects[storageKey] = 0;

        // Сигнал для тестов, ожидающих завершения загрузки.
        _uploadCompleted.TrySetResult();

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
    public void Clear()
    {
        _objects.Clear();
        Interlocked.Exchange(ref _uploadAttempts, 0);
        _uploadCompleted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>
    /// Количество объектов в «бакете». Удобно для ассертов вида
    /// «orphan не остался»: <c>_fixture.StorageService.Count.Should().Be(0)</c>.
    /// </summary>
    public int Count => _objects.Count;

    /// <summary>
    /// Количество вызовов UploadAsync с момента последнего Clear().
    /// Для регрессионных тестов: <c>UploadAttempts.Should().Be(0)</c> —
    /// доказывает, что handler не дошёл до загрузки в S3.
    /// </summary>
    public int UploadAttempts => Volatile.Read(ref _uploadAttempts);

    /// <summary>
    /// Снимок ключей для отладки/ассертов вида «ключ X присутствует/отсутствует».
    /// </summary>
    public IReadOnlyCollection<string> UploadedKeys => _objects.Keys.ToArray();

    /// <summary>
    /// Задача, завершающаяся после первого успешного UploadAsync.
    /// Сбрасывается в <see cref="Clear"/>.
    /// </summary>
    public Task UploadCompleted => _uploadCompleted.Task;
}
