using Amazon.S3;
using Amazon.S3.Model;
using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Models;
using eCommerceOnWeb.Backend.Persistence.Options;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.RegularExpressions;

namespace eCommerceOnWeb.Backend.Persistence.Services;

public sealed class GarageStorageService : IStorageService
{
    private static readonly Regex InvalidCharsRegex =
        new(@"[^a-z0-9\-_]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IAmazonS3 _s3;
    private readonly StorageSettings _settings;

    public GarageStorageService(
        IAmazonS3 s3,
        IOptions<StorageSettings> settings)
    {
        _s3 = s3;
        _settings = settings.Value;
    }

    public async Task<StorageUploadResult> UploadAsync(
        Stream content,
        string fileName,
        string? contentType,
        string folder = "products",
        CancellationToken cancellationToken = default)
    {
        if (content is null)
            throw new ArgumentNullException(nameof(content));

        string storageKey = GenerateStorageKey(fileName, folder);

        PutObjectRequest request = new PutObjectRequest
        {
            BucketName = _settings.BucketName,
            Key = storageKey,
            InputStream = content,
            ContentType = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType,
            UseChunkEncoding = false
        };

        try
        {
            await _s3.PutObjectAsync(request, cancellationToken);
        }
        catch (AmazonS3Exception ex)
        {
            throw new StorageException(
                $"S3 upload failed: {ex.Message}", ex);
        }

        return new StorageUploadResult(
            storageKey,
            GetPublicUrl(storageKey));
    }

    public string GetPublicUrl(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException(
                "Storage key cannot be empty.",
                nameof(storageKey));

        string baseUrl = _settings.PublicBaseUrl.TrimEnd('/');
        string key = storageKey.TrimStart('/');

        return $"{baseUrl}/{key}";
    }

    public string GenerateStorageKey(string fileName, string folder = "products")
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException(
                "File name cannot be empty.",
                nameof(fileName));

        folder = NormalizeFolder(folder);

        string safeFileName = Path.GetFileName(fileName.Trim());

        string extension = Path.GetExtension(safeFileName)
            .Trim()
            .ToLowerInvariant();

        string nameWithoutExtension = Path.GetFileNameWithoutExtension(safeFileName)
            .Trim()
            .ToLowerInvariant();

        nameWithoutExtension = Regex.Replace(nameWithoutExtension, @"\s+", "-");
        nameWithoutExtension = InvalidCharsRegex.Replace(nameWithoutExtension, "-");
        nameWithoutExtension = Regex.Replace(nameWithoutExtension, "-{2,}", "-").Trim('-');

        if (string.IsNullOrWhiteSpace(nameWithoutExtension))
            nameWithoutExtension = "file";

        string uniquePart = Guid.NewGuid().ToString("N");

        return string.IsNullOrWhiteSpace(extension)
            ? $"{folder}/{uniquePart}-{nameWithoutExtension}"
            : $"{folder}/{uniquePart}-{nameWithoutExtension}{extension}";
    }

    private static string NormalizeFolder(string folder)
    {
        folder = string.IsNullOrWhiteSpace(folder) ? "products" : folder.Trim();

        folder = folder.Replace('\\', '/');
        folder = folder.Trim('/');

        if (string.IsNullOrWhiteSpace(folder))
            folder = "products";

        return folder.ToLowerInvariant();
    }

    public async Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException(
                "Storage key cannot be empty.",
                nameof(storageKey));

        DeleteObjectRequest request = new()
        {
            BucketName = _settings.BucketName,
            Key = storageKey.TrimStart('/')
        };

        try
        {
            await _s3.DeleteObjectAsync(request, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // S3 DeleteObject идемпотентен по спецификации (204 даже для
            // несуществующего ключа), но Garage/MinIO в отдельных случаях
            // могут вернуть 404 — считаем успехом. Это важно для cleanup-job:
            // повторный вызов DeleteAsync не должен падать.
        }
        catch (AmazonS3Exception ex)
        {
            throw new StorageException(
                $"S3 delete failed: {ex.Message}", ex);
        }
    }

    public async Task<bool> ExistsAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException(
                "Storage key cannot be empty.",
                nameof(storageKey));

        GetObjectMetadataRequest request = new()
        {
            BucketName = _settings.BucketName,
            Key = storageKey.TrimStart('/')
        };

        try
        {
            await _s3.GetObjectMetadataAsync(request, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (AmazonS3Exception ex)
        {
            throw new StorageException(
                $"S3 metadata check failed: {ex.Message}", ex);
        }
    }
}
