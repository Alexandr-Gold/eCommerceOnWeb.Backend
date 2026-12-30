using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.WebApi.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    private IMediator? _mediator;

    /// <summary>
    /// Лениво получает IMediator из DI.
    /// Избавляет наследников от необходимости внедрять MediatR
    /// через конструктор каждого контроллера.
    /// </summary>
    protected IMediator Mediator =>
        _mediator ??=
            HttpContext.RequestServices.GetRequiredService<IMediator>();

    // --------------------------------------------------------------------
    // Result<T> (Queries, Create)
    // --------------------------------------------------------------------

    protected ActionResult HandleResult<TValue>(Result<TValue> result)
    {
        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return HandleFailure(result.Error);
    }

    // --------------------------------------------------------------------
    // Result (Update, Delete, Activate, Deactivate, ...)
    // --------------------------------------------------------------------

    protected ActionResult HandleResult(Result result)
    {
        if (result.IsSuccess)
        {
            return NoContent();
        }

        return HandleFailure(result.Error);
    }

    // --------------------------------------------------------------------
    // Error → HTTP
    // --------------------------------------------------------------------

    private ObjectResult HandleFailure(Error error)
    {
        int statusCode =
            MapErrorToStatusCode(error.Code);

        return error.ToProblemDetails(
            statusCode,
            this);
    }

    /// <summary>
    /// Преобразует доменный код ошибки в HTTP status code.
    ///
    /// 400 - Bad Request.
    /// 404 - Resource Not Found.
    /// 409 - Conflict (unique constraint).
    /// 422 - Business rule violation.
    /// 500 - Infrastructure failure.
    /// 502 - Bad Gateway — S3 / внешний storage.
    /// При добавлении новых ProductErrors необходимо
    /// дополнить данный метод.
    /// </summary>
    private static int MapErrorToStatusCode(string errorCode) =>
        errorCode switch
        {
            // -----------------------------
            // 404
            // -----------------------------

            "Products.NotFound"
                or "Products.NotAvailable"
                or "Categories.NotFound"
                or "Brands.NotFound"
                => StatusCodes.Status404NotFound,

            // -----------------------------
            // 409
            // -----------------------------

            "Products.SkuAlreadyExists"
                or "Products.GtinAlreadyExists"
                or "Products.ImageAlreadyExists"
                or "Categories.SlugAlreadyExists"
                or "Brands.SlugAlreadyExists"
                or "Brands.NameAlreadyExists"
                => StatusCodes.Status409Conflict,

            // -----------------------------
            // 422
            // -----------------------------

            // ProductErrorCodes.* (Domain/Aggregates/ProductAggregate/ProductErrorCodes.cs)
            "Products.Terminal"
                or "Products.Deleted"
                or "Products.InvalidStatusTransition"
                or "Products.MissingDescription"
                or "Products.MissingPrice"
                or "Products.MissingMainImage"
                or "Products.CannotDeleteWithStock"
                or "Products.CategoryNotFound"
                or "Products.BrandNotFound"
                or "Products.InvalidCreateProductRequest"
                or "Products.InvalidUpdateProductRequest"
                or "Products.InvalidAddImageRequest"
                or "Categories.InvalidCreateCategoryRequest"
                or "Brands.InvalidCreateBrandRequest"
                => StatusCodes.Status422UnprocessableEntity,

            // -----------------------------
            // 500
            // -----------------------------

            "Products.PersistenceError"
                or "Categories.PersistenceError"
                or "Brands.PersistenceError"
                => StatusCodes.Status500InternalServerError,

            // -----------------------------
            // 502
            // -----------------------------

            "Products.StorageUploadFailed"
                 => StatusCodes.Status502BadGateway,

            // -----------------------------
            // 400
            // -----------------------------

            _
                => StatusCodes.Status400BadRequest
        };
}
