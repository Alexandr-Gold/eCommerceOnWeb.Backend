using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeleteProduct;

public sealed class DeleteProductCommandHandler
    : IRequestHandler<DeleteProductCommand, Result>
{
    private readonly IECommerceDbContext _context;

    public DeleteProductCommandHandler(IECommerceDbContext context)
    {
        _context = context;
    }

    public async Task<Result> Handle(
        DeleteProductCommand request,
        CancellationToken cancellationToken)
    {
        // IgnoreQueryFilters — идемпотентность: повторный DELETE на уже
        // soft-deleted товар → Product.Delete() видит IsDeleted → return;
        // → 204 (не 404). Плюс — DELETE на "живой" товар с остатком →
        // 422 CannotDeleteWithStock (не 404).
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
            product.Delete();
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
