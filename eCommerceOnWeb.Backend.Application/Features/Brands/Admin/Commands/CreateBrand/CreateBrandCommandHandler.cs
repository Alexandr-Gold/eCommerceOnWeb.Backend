using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Brands.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Brands.Admin.Commands.CreateBrand;

public sealed class CreateBrandCommandHandler
    : IRequestHandler<CreateBrandCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;

    public CreateBrandCommandHandler(IECommerceDbContext context)
    {
        _context = context;
    }

    public async Task<Result<Guid>> Handle(
        CreateBrandCommand request,
        CancellationToken cancellationToken)
    {
        // Нормализация — совпадает с Brand.Create (slug.Trim().ToLowerInvariant())
        // и BrandConfiguration (Name — trim, case preserved).
        string normalizedSlug = request.Slug
            .Trim()
            .ToLowerInvariant();

        string normalizedName = request.Name.Trim();

        // Brand не soft-deletable (нет IsDeleted / HasQueryFilter) —
        // IgnoreQueryFilters не нужен.

        // 1. Уникальность slug (BrandConfiguration: IX_brands_slug UNIQUE).
        bool slugExists = await _context.Brands
            .AnyAsync(
                b => b.Slug == normalizedSlug,
                cancellationToken);

        if (slugExists)
        {
            return Result<Guid>.Failure(
                BrandErrors.SlugAlreadyExists(normalizedSlug));
        }

        // 2. Уникальность name (BrandConfiguration: IX_brands_name UNIQUE).
        //    Бренды, в отличие от категорий, уникальны и по имени, и по slug.
        bool nameExists = await _context.Brands
            .AnyAsync(
                b => b.Name == normalizedName,
                cancellationToken);

        if (nameExists)
        {
            return Result<Guid>.Failure(
                BrandErrors.NameAlreadyExists(normalizedName));
        }

        Brand brand;

        try
        {
            brand = Brand.Create(
                normalizedName,
                normalizedSlug);

            brand.UpdateDescription(request.Description);
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Failure(
                BrandErrors.FromDomainException(ex));
        }

        _context.Brands.Add(brand);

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
            // Race: два параллельных POST с одинаковым slug/name — оба прошли
            // AnyAsync, оба Create, один — unique violation (IX_brands_slug /
            // IX_brands_name). MVP: PersistenceError (500).
            // Follow-up: BrandDbUpdateExceptionMapper + BrandConstraintNames +
            // HasDatabaseName → точный BrandErrors.SlugAlreadyExists /
            // BrandErrors.NameAlreadyExists.
            return Result<Guid>.Failure(
                BrandErrors.PersistenceError());
        }

        return Result<Guid>.Success(brand.Id);
    }
}
