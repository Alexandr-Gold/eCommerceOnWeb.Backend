using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProductDetails;
using eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;
using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Catalog;

[Route("api/catalog/products")]
public class ProductsController : ApiControllerBase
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
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PaginatedResult<ProductDto>))]
    public async Task<ActionResult<PaginatedResult<ProductDto>>> GetWithPagination(
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? brandId,
        [FromQuery] string? searchTerm,
        [FromQuery] int? pageIndex = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] Dictionary<string, string>? attributes = null,
        CancellationToken cancellationToken = default)
    {
        GetProductsWithPaginationQuery query = new()
        {
            CategoryId = categoryId,
            BrandId = brandId,
            SearchTerm = searchTerm,
            PageIndex = pageIndex,
            PageSize = pageSize,
            Attributes = attributes
        };

        PaginatedResult<ProductDto> result =
            await Mediator.Send(query, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Получить подробную информацию о товаре по его Guid (включая галерею картинок из MinIO)
    /// </summary>
    /// <param name="id">Идентификатор товара</param>
    /// <param name="cancellationToken">Токен отмены запроса</param>
    /// <returns>JSON с данными товара или 404 Not Found</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ProductDetailsDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        // 1. Создаем запрос
        GetProductDetailsQuery query = new GetProductDetailsQuery(id);

        // 2. Отправляем в MediatR. Теперь тип 'result' — это Result<ProductDetailsDto>
        Result<ProductDetailsDto> result = await Mediator.Send(
            query, cancellationToken);

        // 3. Передаем контейнер в базовый метод. 
        // Он сам проверит .IsSuccess, достанет .Value или сгенерирует 404/400 ошибку.
        return HandleResult(result);
    }
}
