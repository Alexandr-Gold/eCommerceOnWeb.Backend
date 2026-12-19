using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Models;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;

public sealed class UploadProductImageCommandHandler
    : IRequestHandler<UploadProductImageCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;
    private readonly IStorageService _storageService;
    private readonly ILogger<UploadProductImageCommandHandler> _logger;

    public UploadProductImageCommandHandler(
        IECommerceDbContext context,
        IStorageService storageService,
        ILogger<UploadProductImageCommandHandler> logger)
    {
        _context = context;
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        UploadProductImageCommand request,
        CancellationToken cancellationToken)
    {
        // Admin: IgnoreQueryFilters — видим soft-deleted (guard в AddImage запретит)
        Product? product = await _context.Products
            .IgnoreQueryFilters()
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        if (product is null)
            return Result<Guid>.Failure(ProductErrors.NotFound(request.ProductId));

        // Проверка редактируемости ДО загрузки в S3 — иначе файл останется
        // сиротой при DomainException из AddImage (soft-deleted / discontinued).
        try
        {
            product.EnsurePresentationEditable();
        }
        catch (DomainException ex)
        {
            _logger.LogInformation(
                "Upload rejected for product {ProductId}: {Reason}",
                request.ProductId, ex.Message);

            return Result<Guid>.Failure(ProductErrors.FromDomainException(ex));
        }

        // 1. Upload в S3 (уже безопасно — доменная проверка пройдена)
        StorageUploadResult upload;
        try
        {
            upload = await _storageService.UploadAsync(
                request.Content,
                request.FileName,
                request.ContentType,
                "products",
                cancellationToken);
        }
        catch (StorageException ex)
        {
            _logger.LogWarning(ex,
                "S3 upload failed for product {ProductId}, file {FileName}",
                request.ProductId, request.FileName);

            return Result<Guid>.Failure(
                ProductErrors.StorageUploadFailed(ex.Message));
        }

        // 2. AddImage + SaveChanges
        try
        {
            ProductImage image = product.AddImage(
                upload.StorageKey,
                request.AltText,
                request.DisplayOrder,
                request.IsMain);

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Image {ImageId} added to product {ProductId}, storageKey {StorageKey}",
                image.Id, request.ProductId, upload.StorageKey);

            return Result<Guid>.Success(image.Id);
        }
        catch (DomainException ex)
        {
            // Сюда попадут только редкие случаи: race по StorageKey в памяти
            // (практически невозможно — ключ GUID от GenerateStorageKey).
            // AltText / DisplayOrder / deleted / discontinued уже отсеяны выше.
            // Best-effort удаляем орфан из S3.
            _logger.LogWarning(ex,
                "Domain guard failed after S3 upload for product {ProductId}, " +
                "cleaning orphan {StorageKey}",
                request.ProductId, upload.StorageKey);

            await TryDeleteOrphanAsync(
                upload.StorageKey,
                request.ProductId,
                cancellationToken);

            return Result<Guid>.Failure(ProductErrors.FromDomainException(ex));
        }
        catch (OperationCanceledException)
        {
            // SaveChangesAsync отменён — орфан в S3. Удаляем с CancellationToken.None,
            // иначе DeleteAsync сам немедленно отменится, и орфан останется.
            _logger.LogInformation(
                "Upload cancelled after S3 upload for product {ProductId}, " +
                "cleaning orphan {StorageKey}",
                request.ProductId, upload.StorageKey);

            await TryDeleteOrphanAsync(
                upload.StorageKey,
                request.ProductId,
                CancellationToken.None);

            throw;
        }
        catch (DbUpdateException ex) when (
            ex.GetBaseException() is not OperationCanceledException)
        {
            // SaveChangesAsync упал (сеть/DB, constraint violation, concurrency
            // conflict) — орфан в S3. Best-effort удаляем.
            _logger.LogError(ex,
                "SaveChanges failed for product {ProductId}, " +
                "cleaning orphan {StorageKey}",
                request.ProductId, upload.StorageKey);

            await TryDeleteOrphanAsync(
                upload.StorageKey,
                request.ProductId,
                cancellationToken);

            return Result<Guid>.Failure(ProductErrors.PersistenceError());
        }
    }

    /// <summary>
    /// Best-effort удаление орфан-файла из S3. Ошибки удаления не пробрасываются —
    /// исходная ошибка (DomainException / DbUpdateException / отмена) важнее.
    /// Если удалить не удалось — орфан подберёт cleanup-job (отдельный PR).
    /// </summary>
    private async Task TryDeleteOrphanAsync(
        string storageKey,
        Guid productId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _storageService.DeleteAsync(storageKey, cancellationToken);

            _logger.LogInformation(
                "Orphan {StorageKey} deleted for product {ProductId}",
                storageKey, productId);
        }
        catch (StorageException ex)
        {
            // Best-effort: не пробрасываем. Cleanup-job обработает позже.
            _logger.LogWarning(ex,
                "Failed to delete orphan {StorageKey} for product {ProductId} — " +
                "cleanup-job required",
                storageKey, productId);
        }
        catch (OperationCanceledException)
        {
            // Не пробрасываем — исходная операция уже отменяется / падает.
            _logger.LogWarning(
                "Orphan {StorageKey} deletion cancelled for product {ProductId} — " +
                "cleanup-job required",
                storageKey, productId);
        }
    }
}