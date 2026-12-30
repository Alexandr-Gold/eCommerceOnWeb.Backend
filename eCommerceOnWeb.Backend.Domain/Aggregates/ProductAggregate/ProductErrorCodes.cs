namespace eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
/// <summary>
/// Стабильные коды бизнес-ошибок агрегата Product.
///
/// Формат "Products.Xxx" — единый с Application-level ProductErrors.*
/// (Products.NotFound, Products.SkuAlreadyExists, ...). Frontend парсит
/// одним regex ^Products\., не завязываясь на текст сообщения.
///
/// Использование:
///   throw new DomainException(
///       ProductErrorCodes.Terminal,
///       "Снятый с производства товар нельзя снова активировать.");
///
/// При добавлении нового кода — добавить case в
/// ApiControllerBase.MapErrorToStatusCode (WebApi).
/// </summary>
public static class ProductErrorCodes
{
    /// <summary>Товар soft-deleted (IsDeleted = true) — мутировать нельзя.</summary>
    public const string Deleted = "Products.Deleted";

    /// <summary>Статус терминальный (Discontinued) — lifecycle-изменения запрещены.</summary>
    public const string Terminal = "Products.Terminal";

    /// <summary>Недопустимый переход статуса (например, Draft → Inactive).</summary>
    public const string InvalidStatusTransition = "Products.InvalidStatusTransition";

    /// <summary>Нельзя опубликовать без описания (Activate при пустом Description).</summary>
    public const string MissingDescription = "Products.MissingDescription";

    /// <summary>Нельзя опубликовать без цены (Activate при Price &lt;= 0).</summary>
    public const string MissingPrice = "Products.MissingPrice";

    /// <summary>Нельзя опубликовать без изображения (Activate при пустой галерее).</summary>
    public const string MissingMainImage = "Products.MissingMainImage";

    /// <summary>Нельзя удалить товар, пока на складе есть остаток (не терминальный статус).</summary>
    public const string CannotDeleteWithStock = "Products.CannotDeleteWithStock";
}
