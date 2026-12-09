using eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.UpdateProduct;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.WebApi.Contracts.Admin;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Admin;

public sealed class AdminProductsController : ApiControllerBase
{
    /// <summary>
    /// Обновляет карточку товара.
    ///
    /// ProductId берётся только из маршрута.
    /// Изменение lifecycle (Activate, Deactivate, Discontinue),
    /// а также управление изображениями выполняются отдельными use case.
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        UpdateProductCommand command = new(
            ProductId: id,

            Name: request.Name,
            Description: request.Description,

            Sku: request.Sku,
            Gtin: request.Gtin,
            ModelNumber: request.ModelNumber,

            CategoryId: request.CategoryId,
            BrandId: request.BrandId,

            PriceAmount: request.PriceAmount,
            PriceCurrency: request.PriceCurrency,

            WarrantyMonths: request.WarrantyMonths,

            DimWidthCm: request.DimWidthCm,
            DimHeightCm: request.DimHeightCm,
            DimDepthCm: request.DimDepthCm,
            DimWeightKg: request.DimWeightKg,

            Attributes: request.Attributes);

        Result result = await Mediator.Send(
            command,
            cancellationToken);

        return HandleResult(result);
    }
}
