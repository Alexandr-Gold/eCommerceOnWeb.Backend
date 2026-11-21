using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Commands.CreateProduct;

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
                    object value = ConvertAttributeValue(attribute.Value);
                    product.SetAttribute(attribute.Key, value);
                }
            }
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Failure(
                ProductErrors.InvalidCreateProductRequest(ex.Message));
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
        {
            return ProductDbUpdateExceptionMapper.MapCreateProduct(
                ex,
                _constraintDetector,
                normalizedSku,
                normalizedGtin,
                request.CategoryId,
                request.BrandId);
        }

        return Result<Guid>.Success(product.Id);
    }

    private static object ConvertAttributeValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String =>
                value.GetString()
                ?? throw new DomainException(
                    "Строковое значение атрибута не может быть null."),

            JsonValueKind.Number when value.TryGetInt64(out long number) =>
                number,

            JsonValueKind.Number when value.TryGetDecimal(out decimal number) =>
                number,

            JsonValueKind.True => true,
            JsonValueKind.False => false,

            JsonValueKind.Null =>
                throw new DomainException(
                    "Атрибут не может иметь значение null."),

            JsonValueKind.Number =>
                throw new DomainException(
                    "Числовое значение атрибута выходит за допустимый диапазон."),

            _ =>
                throw new DomainException(
                    "Неподдерживаемый тип значения атрибута.")
        };
    }
}