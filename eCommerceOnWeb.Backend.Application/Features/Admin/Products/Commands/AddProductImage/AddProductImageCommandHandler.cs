using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Admin.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.AddProductImage;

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

    public async Task<Result<Guid>> Handle(
        AddProductImageCommand request,
        CancellationToken cancellationToken)
    {
        Product? product = await _context.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(
                p => p.Id == request.ProductId,
                cancellationToken);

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
                ProductErrors.InvalidAddImageRequest(ex.Message));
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