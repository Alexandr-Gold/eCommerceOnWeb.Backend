using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;

namespace eCommerceOnWeb.Backend.Application.Features.Brands.Errors;

public static class BrandErrors
{
    public static Error NotFound(Guid id) =>
        new(
            "Brands.NotFound",
            $"Бренд с идентификатором '{id}' не найден.");

    public static Error SlugAlreadyExists(string slug) =>
        new(
            "Brands.SlugAlreadyExists",
            $"Бренд со slug '{slug}' уже существует.");

    public static Error NameAlreadyExists(string name) =>
        new(
            "Brands.NameAlreadyExists",
            $"Бренд с именем '{name}' уже существует.");

    public static Error InvalidCreateBrandRequest(string message) =>
        new(
            "Brands.InvalidCreateBrandRequest",
            message);

    public static Error PersistenceError() =>
        new(
            "Brands.PersistenceError",
            "Не удалось сохранить бренд из-за ошибки хранилища. " +
            "Повторите попытку позже.");

    public static Error FromDomainException(DomainException exception) =>
        Error.Create(exception.Code, exception.Message);
}
