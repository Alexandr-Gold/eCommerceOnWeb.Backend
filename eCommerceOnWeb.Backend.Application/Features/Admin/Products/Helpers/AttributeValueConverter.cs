using eCommerceOnWeb.Backend.Domain.Exceptions;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Helpers;

internal static class AttributeValueConverter
{
    public static object Convert(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String =>
                value.GetString()
                ?? throw new DomainException(
                    "Строковое значение атрибута не может быть null."),

            JsonValueKind.Number when
                value.TryGetInt64(out long number) =>
                number,

            JsonValueKind.Number when
                value.TryGetDecimal(out decimal number) =>
                number,

            JsonValueKind.True =>
                true,

            JsonValueKind.False =>
                false,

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