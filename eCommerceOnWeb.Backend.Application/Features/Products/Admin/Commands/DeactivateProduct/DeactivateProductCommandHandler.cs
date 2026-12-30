using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeactivateProduct;

public sealed class DeactivateProductCommandHandler
    : IRequestHandler<DeactivateProductCommand, Result>
{
    private readonly IECommerceDbContext _context;

    public DeactivateProductCommandHandler(IECommerceDbContext context)
    {
        _context = context;
    }

    public async Task<Result> Handle(
        DeactivateProductCommand request,
        CancellationToken cancellationToken)
    {
        Product? product = await _context.Products
            .IgnoreQueryFilters()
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
            product.Deactivate();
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
