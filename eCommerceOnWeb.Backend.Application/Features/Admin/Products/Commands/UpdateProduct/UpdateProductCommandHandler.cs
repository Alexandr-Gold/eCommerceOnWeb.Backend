using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Admin.Products.DTOs;
using eCommerceOnWeb.Backend.Application.Features.Admin.Products.Errors;
using eCommerceOnWeb.Backend.Application.Features.Admin.Products.Helpers;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.UpdateProduct;
public sealed class UpdateProductCommandHandler
    : IRequestHandler<UpdateProductCommand, Result>
{
    private readonly IECommerceDbContext _context;
    private readonly IDbConstraintViolationDetector _constraintDetector;

    public UpdateProductCommandHandler(
        IECommerceDbContext context,
        IDbConstraintViolationDetector constraintDetector)
    {
        _context = context;
        _constraintDetector = constraintDetector;
    }

    public async Task<Result> Handle(
        UpdateProductCommand request,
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

        string normalizedSku = request.Sku
            .Trim()
            .ToUpperInvariant();

        string? normalizedGtin = string.IsNullOrWhiteSpace(request.Gtin)
            ? null
            : request.Gtin.Trim();

        if (product.Sku != normalizedSku)
        {
            // Pre-check — оптимизация UX, НЕ защита от гонок.
            // Гарантия уникальности:
            // unique index в БД + обработка DbUpdateException ниже.
            bool skuExists = await _context.Products
                .IgnoreQueryFilters()
                .AnyAsync(
                    p => p.Sku == normalizedSku
                         && p.Id != request.ProductId,
                    cancellationToken);

            if (skuExists)
            {
                return Result.Failure(
                    ProductErrors.SkuAlreadyExists(normalizedSku));
            }
        }

        // Pre-check GTIN только если изменилось и не null.
        if (normalizedGtin is not null
            && product.Gtin != normalizedGtin)
        {
            // IgnoreQueryFilters() включает soft-deleted товары:
            // GTIN остаётся зарезервированным, если он был указан ранее.
            bool gtinExists = await _context.Products
                .IgnoreQueryFilters()
                .AnyAsync(
                    p => p.Gtin == normalizedGtin
                         && p.Id != request.ProductId,
                    cancellationToken);

            if (gtinExists)
            {
                return Result.Failure(
                    ProductErrors.GtinAlreadyExists(normalizedGtin));
            }
        }

        try
        {
            Money price = Money.Create(
                request.PriceAmount,
                request.PriceCurrency);

            Dimensions dimensions = Dimensions.Create(
                request.DimWidthCm,
                request.DimHeightCm,
                request.DimDepthCm,
                request.DimWeightKg);

            product.Rename(request.Name);

            product.ChangeSku(normalizedSku);

            product.ChangeModelNumber(
                request.ModelNumber);

            product.ChangeCategory(
                request.CategoryId);

            product.ChangeBrand(
                request.BrandId);

            product.ChangeGtin(
                normalizedGtin);

            product.ChangePrice(price);

            product.UpdateDescription(
                request.Description);

            product.UpdateWarranty(
                request.WarrantyMonths);

            product.UpdateShippingDimensions(
                dimensions);

            if (request.Attributes is { Count: > 0 })
            {
                foreach (ProductAttributeDto attribute in request.Attributes)
                {
                    object value = AttributeValueConverter.Convert(
                        attribute.Value);

                    product.SetAttribute(
                        attribute.Key,
                        value);
                }
            }
        }
        catch (DomainException ex)
        {
            return Result.Failure(
                ProductErrors.InvalidUpdateProductRequest(
                    ex.Message));
        }

        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbUpdateException ex)
             when (ex.GetBaseException() is not OperationCanceledException)
        {
            Error error = ProductDbUpdateExceptionMapper.GetProductError(
                ex,
                _constraintDetector,
                normalizedSku,
                normalizedGtin,
                request.CategoryId,
                request.BrandId);

            return Result.Failure(error);
        }

        return Result.Success();
    }
}
