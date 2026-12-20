namespace eCommerceOnWeb.Backend.Application.Common.Exceptions;
/// <summary>
/// Инфраструктурная ошибка storage (S3 / сеть). Application не знает
/// про AmazonS3Exception — GarageStorageService оборачивает.
/// </summary>
public sealed class StorageException : Exception
{
    public StorageException(string message, Exception? inner = null)
        : base(message, inner) { }
}
