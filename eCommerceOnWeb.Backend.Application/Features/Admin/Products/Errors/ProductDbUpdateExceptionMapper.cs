using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Errors;

internal static class ProductDbUpdateExceptionMapper
{
    public static Error GetProductError(
        DbUpdateException ex,
        IDbConstraintViolationDetector constraintDetector,
        string normalizedSku,
        string? normalizedGtin,
        Guid categoryId,
        Guid brandId)
    {
        if (!constraintDetector.TryDetect(ex, out ConstraintViolation violation))
        {
            return ProductErrors.PersistenceError();
        }

        return violation.Kind switch
        {
            ConstraintKind.Unique
                when Matches(
                    violation,
                    ProductConstraintNames.SkuUniqueIndex) =>
                ProductErrors.SkuAlreadyExists(normalizedSku),

            ConstraintKind.Unique
                when normalizedGtin is not null &&
                     Matches(
                         violation,
                         ProductConstraintNames.GtinUniqueIndex) =>
                ProductErrors.GtinAlreadyExists(normalizedGtin),

            ConstraintKind.ForeignKey
                when Matches(
                    violation,
                    ProductConstraintNames.CategoryForeignKey) =>
                ProductErrors.CategoryNotFound(categoryId),

            ConstraintKind.ForeignKey
                when Matches(
                    violation,
                    ProductConstraintNames.BrandForeignKey) =>
                ProductErrors.BrandNotFound(brandId),

            _ => ProductErrors.PersistenceError()
        };
    }

    public static Error GetImageError(
        DbUpdateException ex,
        IDbConstraintViolationDetector constraintDetector,
        string storageKey,
        Guid productId)
    {
        if (!constraintDetector.TryDetect(ex, out ConstraintViolation violation))
        {
            return ProductErrors.PersistenceError();
        }

        return violation.Kind switch
        {
            ConstraintKind.Unique
                when Matches(
                    violation,
                    ProductConstraintNames.ImageStorageKeyUniqueIndex) =>
                ProductErrors.ImageAlreadyExists(storageKey),

            ConstraintKind.ForeignKey
                when Matches(
                    violation,
                    ProductConstraintNames.ImageProductForeignKey) =>
                ProductErrors.NotFound(productId),

            _ => ProductErrors.PersistenceError()
        };
    }

    private static bool Matches(
        ConstraintViolation violation,
        string expectedConstraintName)
    {
        return string.Equals(
            violation.ConstraintName,
            expectedConstraintName,
            StringComparison.OrdinalIgnoreCase);
    }
}