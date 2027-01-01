using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.ActivateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.CreateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeactivateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeleteProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DiscontinueProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UpdateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductForEdit;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.WebApi.Contracts.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Admin;

[Route("api/admin/products")]
public sealed class AdminProductsController : ApiControllerBase
{
    /// <summary>
    /// Получить список товаров с фильтрацией и пагинацией (Каталог).
    /// </summary>
    /// <param name="query">Параметры фильтрации и пагинации</param>
    /// <returns>Постраничный список товаров</returns>
    /// <summary>
    /// Получить список товаров с фильтрацией и пагинацией (Каталог).
    ///
    /// Attributes — JSONB filter: ?attributes[Color]=Desert+Titanium&amp;attributes[Storage]=256+GB
    /// (exact match, case-sensitive, values as strings).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PaginatedResult<AdminProductListDto>>> GetProducts(
    [FromQuery] GetProductsRequest request,
    [FromQuery] Dictionary<string, string>? attributes,
    CancellationToken cancellationToken)
    {
        GetProductsForAdminQuery query = new(
            request.CategoryId,
            request.BrandId,
            request.Status,
            request.SearchTerm,
            request.PageIndex,
            request.PageSize,
            attributes);

        PaginatedResult<AdminProductListDto> result =
            await Mediator.Send(query, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Получить карточку товара для admin-формы редактирования.
    ///
    /// IgnoreQueryFilters — видит soft-deleted (IsDeleted = true,
    /// Status = Draft/Active/Inactive/Discontinued).
    /// Возвращает AdminProductEditDto: MainImageUrl (только главное
    /// изображение) + Attributes (JSONB, ProductAttributeDto).
    ///
    /// Полная галерея — отдельный запрос (GetProductImagesQuery, later).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AdminProductEditDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        Result<AdminProductEditDto> result = await Mediator.Send(
            new GetProductForEditQuery(id), cancellationToken);

        return HandleResult(result);
    }

    /// <summary>
    /// Создаёт карточку товара (Product.Create → Status = Draft).
    ///
    /// Публикация в каталог:
    ///   1. POST /api/admin/products/{id}/images (multipart, isMain = true)
    ///   2. POST /api/admin/products/{id}/activate
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(Guid))]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateProductCommand command,
        CancellationToken cancellationToken)
    {
        Result<Guid> result = await Mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return HandleResult(result);   // 409 SkuAlreadyExists / GtinAlreadyExists;
                                           // 422 CategoryNotFound / BrandNotFound / InvalidCreateProductRequest
        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value });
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

    /// <summary>
    /// Активирует товар (Draft / Inactive → Active).
    /// Требует: Description, Price &gt; 0, main image (IsMain = true).
    /// Active → no-op; Discontinued → 422 (Terminal); Deleted → 422.
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Activate(
        Guid id,
        CancellationToken cancellationToken)
    {
        Result result = await Mediator.Send(
            new ActivateProductCommand(id), cancellationToken);

        return HandleResult(result);
    }

    /// <summary>
    /// Деактивирует товар (Active → Inactive).
    /// Draft → 422 (InvalidStatusTransition); Discontinued → 422 (Terminal);
    /// Inactive → no-op.
    /// </summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Deactivate(
        Guid id,
        CancellationToken cancellationToken)
    {
        Result result = await Mediator.Send(
            new DeactivateProductCommand(id), cancellationToken);

        return HandleResult(result);
    }

    /// <summary>
    /// Снимает товар с производства (любой не-терминальный → Discontinued).
    /// Возврат в продажу запрещён (терминальный статус).
    /// Reason — опционально (сохраняется в ProductDiscontinuedEvent).
    /// </summary>
    [HttpPost("{id:guid}/discontinue")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Discontinue(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
        DiscontinueProductRequest? request,
        CancellationToken cancellationToken)
    {
        Result result = await Mediator.Send(
            new DiscontinueProductCommand(id, request?.Reason),
            cancellationToken);

        return HandleResult(result);
    }

    /// <summary>
    /// Мягко удаляет товар (soft delete, IsDeleted = true).
    /// Требует: StockQuantity == 0 или терминальный статус (Discontinued).
    /// Идемпотентно (повторный вызов → 204).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        Result result = await Mediator.Send(
            new DeleteProductCommand(id), cancellationToken);

        return HandleResult(result);
    }
}
