using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products;

internal static class ProductDbUpdateExceptionMapper
{
    public static Result<Guid> MapCreateProduct(
        DbUpdateException ex,
        IDbConstraintViolationDetector constraintDetector,
        string normalizedSku,
        string? normalizedGtin,
        Guid categoryId,
        Guid brandId)
    {
        if (!constraintDetector.TryDetect(ex, out ConstraintViolation violation))
        {
            return Result<Guid>.Failure(ProductErrors.PersistenceError());
        }

        return violation.Kind switch
        {
            ConstraintKind.Unique when
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.SkuUniqueIndex,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.SkuAlreadyExists(normalizedSku)),

            ConstraintKind.Unique when
                normalizedGtin is not null &&
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.GtinUniqueIndex,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.GtinAlreadyExists(normalizedGtin)),

            ConstraintKind.ForeignKey when
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.CategoryForeignKey,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.CategoryNotFound(categoryId)),

            ConstraintKind.ForeignKey when
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.BrandForeignKey,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.BrandNotFound(brandId)),

            _ => Result<Guid>.Failure(ProductErrors.PersistenceError())
        };
    }

    public static Result<Guid> MapAddProductImage(
        DbUpdateException ex,
        IDbConstraintViolationDetector constraintDetector,
        string storageKey,
        Guid productId)
    {
        if (!constraintDetector.TryDetect(ex, out ConstraintViolation violation))
        {
            return Result<Guid>.Failure(ProductErrors.PersistenceError());
        }

        return violation.Kind switch
        {
            ConstraintKind.Unique when
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.ImageStorageKeyUniqueIndex,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.ImageAlreadyExists(storageKey)),

            ConstraintKind.ForeignKey when
                string.Equals(
                    violation.ConstraintName,
                    ProductConstraintNames.ImageProductForeignKey,
                    StringComparison.OrdinalIgnoreCase) =>
                Result<Guid>.Failure(
                    ProductErrors.NotFound(productId)),

            _ => Result<Guid>.Failure(ProductErrors.PersistenceError())
        };
    }
}
