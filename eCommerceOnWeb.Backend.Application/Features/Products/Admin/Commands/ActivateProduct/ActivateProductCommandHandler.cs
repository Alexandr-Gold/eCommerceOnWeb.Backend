using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.ActivateProduct;

public sealed class ActivateProductCommandHandler
    : IRequestHandler<ActivateProductCommand, Result>
{
    private readonly IECommerceDbContext _context;

    public ActivateProductCommandHandler(IECommerceDbContext context)
    {
        _context = context;
    }

    public async Task<Result> Handle(
        ActivateProductCommand request,
        CancellationToken cancellationToken)
    {
        // Admin: IgnoreQueryFilters — видим soft-deleted (Activate → ThrowIfDeleted → 422).
        // Include(Images) — Activate() проверяет _images.Any(i => i.IsMain).
        Product? product = await _context.Products
            .IgnoreQueryFilters()
            .Include(p => p.Images)
            .FirstOrDefaultAsync(
                p => p.Id == request.ProductId,
                cancellationToken);

        if (product is null)
        {
            return Result.Failure(
                ProductErrors.NotFound(request.ProductId));
        }

        try
        {
            product.Activate();
        }
        catch (DomainException ex)
        {
            return Result.Failure(
                ProductErrors.FromDomainException(ex));
        }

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
            return Result.Failure(ProductErrors.PersistenceError());
        }

        return Result.Success();
    }
}
