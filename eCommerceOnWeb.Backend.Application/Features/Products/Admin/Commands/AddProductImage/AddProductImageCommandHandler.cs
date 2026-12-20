using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.AddProductImage;

/// <summary>
/// Низкоуровневый handler добавления изображения к продукту.
/// Принимает готовый <see cref="AddProductImageCommand.StorageKey"/> — файл
/// уже загружен в S3 клиентом (presigned URL, bulk-import, миграция, seed).
///
/// Для multipart-загрузки через API используйте
/// <see cref="UploadProductImageCommandHandler"/>: он сам загружает файл в S3
/// через IStorageService и генерирует StorageKey.
///
/// См. также: <see cref="AddProductImageCommand"/>.
/// </summary>
public sealed class AddProductImageCommandHandler
    : IRequestHandler<AddProductImageCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;
    private readonly IDbConstraintViolationDetector _constraintDetector;

    public AddProductImageCommandHandler(
        IECommerceDbContext context,
        IDbConstraintViolationDetector constraintDetector)
    {
        _context = context;
        _constraintDetector = constraintDetector;
    }

    // IgnoreQueryFilters нужен для симметрии с UploadProductImageCommandHandler:
    // soft-deleted продукт должен находиться, чтобы AddImage мог бросить
    // DomainException → 422 Products.Deleted (а не 404 NotFound).
    public async Task<Result<Guid>> Handle(
        AddProductImageCommand request,
        CancellationToken cancellationToken)
    {
        Product? product = await _context.Products
            .IgnoreQueryFilters()
            .Include(p => p.Images)
            .FirstOrDefaultAsync(
                    p => p.Id == request.ProductId, cancellationToken);

        if (product is null)
        {
            return Result<Guid>.Failure(
                ProductErrors.NotFound(request.ProductId));
        }

        string storageKey = request.StorageKey.Trim();

        try
        {
            product.AddImage(
                storageKey,
                request.AltText,
                request.DisplayOrder,
                request.IsMain);
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Failure(
                ProductErrors.FromDomainException(ex));
        }

        ProductImage image = product.Images.Single(
            i => i.StorageKey == storageKey);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbUpdateException ex)
            when (ex.GetBaseException() is not OperationCanceledException)
        {
            Error error = ProductDbUpdateExceptionMapper.GetImageError(
                ex,
                _constraintDetector,
                storageKey,
                request.ProductId);

            return Result<Guid>.Failure(error);
        }

        return Result<Guid>.Success(image.Id);
    }
}
