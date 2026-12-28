using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Categories.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Categories.Admin.Commands.CreateCategory;

public sealed class CreateCategoryCommandHandler
    : IRequestHandler<CreateCategoryCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;

    public CreateCategoryCommandHandler(IECommerceDbContext context)
    {
        _context = context;
    }

    public async Task<Result<Guid>> Handle(
        CreateCategoryCommand request,
        CancellationToken cancellationToken)
    {
        // Нормализуем slug — совпадает с Category.Create (slug.Trim().ToLowerInvariant()).
        // Проверка идёт по нормализованному значению — «Smartphones» и «smartphones»
        // считаются одним и тем же slug.
        string normalizedSlug = request.Slug
            .Trim()
            .ToLowerInvariant();

        // Category не soft-deletable (нет IsDeleted / HasQueryFilter) — IgnoreQueryFilters не нужен.
        bool slugExists = await _context.Categories
            .AnyAsync(
                c => c.Slug == normalizedSlug,
                cancellationToken);

        if (slugExists)
        {
            return Result<Guid>.Failure(
                CategoryErrors.SlugAlreadyExists(normalizedSlug));
        }

        Category category;

        try
        {
            category = Category.Create(
                request.Name,
                normalizedSlug);

            category.UpdateDescription(request.Description);
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Failure(
                CategoryErrors.FromDomainException(ex));
        }

        _context.Categories.Add(category);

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
            // Race: два параллельных POST с одинаковым slug — оба прошли AnyAsync,
            // оба Create, один — unique violation (IX_categories_slug).
            // MVP: PersistenceError (500).
            // Follow-up: CategoryDbUpdateExceptionMapper (по аналогии с
            // ProductDbUpdateExceptionMapper) + CategoryConstraintNames + HasDatabaseName
            // → точный CategoryErrors.SlugAlreadyExists.
            return Result<Guid>.Failure(
                CategoryErrors.PersistenceError());
        }

        return Result<Guid>.Success(category.Id);
    }
}
