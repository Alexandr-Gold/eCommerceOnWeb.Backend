namespace eCommerceOnWeb.Backend.Domain.Common;

public sealed record Error(string Code, string Message)
{
    public static readonly Error None =
        new(string.Empty, string.Empty);

    public static readonly Error NullValue =
        new("Error.NullValue", "Значение не может быть пустым.");

    /// <summary>
    /// Создаёт Error с валидацией Code/Message (не пустые).
    /// Для production-ошибок (ProductErrors.*, FromDomainException).
    /// <c>None</c>/<c>NullValue</c> — через прямое создание (пустой Code — валиден
    /// только для None).
    /// </summary>
    public static Error Create(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new(code, message);
    }
}
