using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductForEdit;

public sealed class GetProductForEditQueryHandler
    : IRequestHandler<GetProductForEditQuery, Result<AdminProductEditDto>>
{
    private readonly IECommerceDbContext _context;
    private readonly IStorageService _storageService;

    public GetProductForEditQueryHandler(
        IECommerceDbContext context,
        IStorageService storageService)
    {
        _context = context;
        _storageService = storageService;
    }

    public async Task<Result<AdminProductEditDto>> Handle(
        GetProductForEditQuery request,
        CancellationToken cancellationToken)
    {
        Product? product = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Images.Where(i => i.IsMain))
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        if (product is null)
        {
            return Result<AdminProductEditDto>.Failure(
                ProductErrors.NotFound(request.ProductId));
        }

        ProductImage? mainImage = product.Images.FirstOrDefault(i => i.IsMain);

        string? mainImageUrl = mainImage is null
            ? null
            : _storageService.GetPublicUrl(mainImage.StorageKey);

        IReadOnlyCollection<ProductAttributeDto> attributes = product.Attributes
            .GetValues()
            .Select(kvp => new ProductAttributeDto(
                kvp.Key,
                kvp.Value is JsonElement el
                    ? el
                    : JsonSerializer.SerializeToElement(kvp.Value)))
            .ToList();

        AdminProductEditDto dto = new(
            Id: product.Id,
            Name: product.Name,
            Description: product.Description,
            Sku: product.Sku,
            Gtin: product.Gtin,
            ModelNumber: product.ModelNumber,
            Status: product.Status,
            IsDeleted: product.IsDeleted,
            PriceAmount: product.Price.Amount,
            PriceCurrency: product.Price.Currency,
            StockQuantity: product.StockQuantity,
            WarrantyMonths: product.WarrantyMonths,
            DimWidthCm: product.ShippingDimensions.WidthCm,
            DimHeightCm: product.ShippingDimensions.HeightCm,
            DimDepthCm: product.ShippingDimensions.DepthCm,
            DimWeightKg: product.ShippingDimensions.WeightKg,
            CategoryId: product.CategoryId,
            BrandId: product.BrandId,
            Attributes: attributes,
            MainImageUrl: mainImageUrl);

        return Result<AdminProductEditDto>.Success(dto);
    }
}
