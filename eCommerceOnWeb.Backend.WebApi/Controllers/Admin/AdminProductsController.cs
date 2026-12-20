using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UpdateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.WebApi.Contracts.Admin;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Admin;

[Route("api/admin/products")]
public sealed class AdminProductsController : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginatedResult<AdminProductListDto>>> GetProducts(
    [FromQuery] GetProductsRequest request,
    CancellationToken cancellationToken)
    {
        GetProductsForAdminQuery query = new(
            request.CategoryId,
            request.BrandId,
            request.Status,
            request.SearchTerm,
            request.PageIndex,
            request.PageSize);

        PaginatedResult<AdminProductListDto> result =
            await Mediator.Send(query, cancellationToken);

        return Ok(result);
    }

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

        Result result =
            await Mediator.Send(command, cancellationToken);

        return HandleResult(result);
    }

    [HttpPost("{id:guid}/images")]
    [RequestSizeLimit(10 * 1024 * 1024)]           // 10 MB
    [IgnoreAntiforgeryToken]                       // multipart без CSRF-токена (admin API)
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> UploadImage(
    Guid id,
    IFormFile file,
    [FromForm] string altText,
    [FromForm] int displayOrder,
    [FromForm] bool isMain,
    CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Validation failed.",
                Detail = "File is empty.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        await using Stream stream = file.OpenReadStream();

        Result<Guid> result = await Mediator.Send(
            new UploadProductImageCommand(
                id, stream, file.FileName, file.ContentType,
                altText, displayOrder, isMain),
            cancellationToken);

        if (result.IsFailure)
            return HandleResult(result);   // ProblemDetails (404 / 422 / 502)

        return Created(
            $"/api/admin/products/{id}/images/{result.Value}",
            new { id = result.Value });
    }
}
