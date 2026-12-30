using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Application.Features.Products.Errors;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProductDetails;

public sealed class GetProductDetailsQueryHandler
    : IRequestHandler<GetProductDetailsQuery, Result<ProductDetailsDto>>
{
    private readonly IECommerceDbContext _context;
    private readonly IStorageService _storageService;

    public GetProductDetailsQueryHandler(
        IECommerceDbContext context,
        IStorageService storageService)
    {
        _context = context;
        _storageService = storageService;
    }

    public async Task<Result<ProductDetailsDto>> Handle(
        GetProductDetailsQuery request,
        CancellationToken cancellationToken)
    {
        // Public catalog показывает ТОЛЬКО Active.
        // Draft / Inactive / Discontinued → null → NotFound (404), не раскрываем
        // существование (нельзя угадать Id «в разработке»).
        // Soft-deleted отсекается HasQueryFilter(!IsDeleted).
        Product? product = await _context.Products
            .AsNoTracking()
            .Where(p => p.Id == request.Id &&
                        p.Status == ProductStatus.Active)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
        {
            return Result<ProductDetailsDto>.Failure(
                ProductErrors.NotFound(request.Id));
        }

        List<ProductImageDto> imagesDto = product.Images
            .OrderBy(img => img.DisplayOrder)
            .Select(img => new ProductImageDto(
                img.Id,
                _storageService.GetPublicUrl(img.StorageKey),
                img.AltText,
                img.DisplayOrder,
                img.IsMain))
            .ToList();

        IReadOnlyDictionary<string, object> attributes =
            product.Attributes.GetValues();

        ProductDetailsDto dto = new(
            product.Id,
            product.Name,
            product.Sku,
            product.Price.Amount,
            product.Price.Currency,
            product.StockQuantity,
            product.Description,
            product.WarrantyMonths,
            product.CategoryId,
            product.BrandId,
            imagesDto,
            attributes);

        return Result<ProductDetailsDto>.Success(dto);
    }
}
