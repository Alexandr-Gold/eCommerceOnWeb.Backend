using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Commands.AddProductImage;

public sealed class AddProductImageCommandHandler
    : IRequestHandler<AddProductImageCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;
    private readonly IDbConstraintViolationDetector _constraintViolationDetector;

    public AddProductImageCommandHandler(
        IECommerceDbContext context,
        IDbConstraintViolationDetector constraintViolationDetector)
    {
        _context = context;
        _constraintViolationDetector = constraintViolationDetector;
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
        {
            return ProductDbUpdateExceptionMapper.MapAddProductImage(
                ex,
                _constraintViolationDetector,
                storageKey,
                request.ProductId);
        }

        return Result<Guid>.Success(image.Id);
    }
}