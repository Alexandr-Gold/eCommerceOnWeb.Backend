using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Application.Features.Products.Helpers;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.CreateProduct;

public sealed class CreateProductCommandHandler
    : IRequestHandler<CreateProductCommand, Result<Guid>>
{
    private readonly IECommerceDbContext _context;
    private readonly IDbConstraintViolationDetector _constraintDetector;

    public CreateProductCommandHandler(
        IECommerceDbContext context,
        IDbConstraintViolationDetector constraintDetector)
    {
        _context = context;
        _constraintDetector = constraintDetector;
    }

    public async Task<Result<Guid>> Handle(
        CreateProductCommand request,
        CancellationToken cancellationToken)
    {
        string normalizedSku = request.Sku
            .Trim()
            .ToUpperInvariant();

        bool skuExists = await _context.Products
            .IgnoreQueryFilters()
            .AnyAsync(p => p.Sku == normalizedSku, cancellationToken);

        if (skuExists)
        {
            return Result<Guid>.Failure(
                ProductErrors.SkuAlreadyExists(normalizedSku));
        }

        string? normalizedGtin = string.IsNullOrWhiteSpace(request.Gtin)
            ? null
            : request.Gtin.Trim();

        if (normalizedGtin is not null)
        {
            bool gtinExists = await _context.Products
                .IgnoreQueryFilters()
                .AnyAsync(p => p.Gtin == normalizedGtin, cancellationToken);

            if (gtinExists)
            {
                return Result<Guid>.Failure(
                    ProductErrors.GtinAlreadyExists(normalizedGtin));
            }
        }

        Product product;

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

            product = Product.Create(
                request.Name,
                normalizedSku,
                normalizedGtin,
                request.ModelNumber,
                price,
                request.CategoryId,
                request.BrandId,
                request.Description,
                request.WarrantyMonths,
                dimensions,
                request.InitialStock);

            if (request.Attributes is { Count: > 0 })
            {
                foreach (ProductAttributeDto attribute in request.Attributes)
                {
                    object value = AttributeValueConverter.Convert(
                        attribute.Value);
                    product.SetAttribute(attribute.Key, value);
                }
            }
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Failure(ProductErrors.FromDomainException(ex));
            //     ^^^^^^ — non-generic, т.к. return type Result<Guid>
        }

        _context.Products.Add(product);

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
            Error error = ProductDbUpdateExceptionMapper.GetProductError(
                ex,
                _constraintDetector,
                normalizedSku,
                normalizedGtin,
                request.CategoryId,
                request.BrandId);

            return Result<Guid>.Failure(error);
        }
        return Result<Guid>.Success(product.Id);
    }
}
