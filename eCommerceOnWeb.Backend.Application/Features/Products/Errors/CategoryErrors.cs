
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;

namespace eCommerceOnWeb.Backend.Application.Features.Categories.Errors;

public static class CategoryErrors
{
    public static Error NotFound(Guid id) =>
        new(
            "Categories.NotFound",
            $"Категория с идентификатором '{id}' не найдена.");

    public static Error SlugAlreadyExists(string slug) =>
        new(
            "Categories.SlugAlreadyExists",
            $"Категория со slug '{slug}' уже существует.");

    public static Error InvalidCreateCategoryRequest(string message) =>
        new(
            "Categories.InvalidCreateCategoryRequest",
            message);

    public static Error PersistenceError() =>
        new(
            "Categories.PersistenceError",
            "Не удалось сохранить категорию из-за ошибки хранилища. " +
            "Повторите попытку позже.");

    public static Error FromDomainException(DomainException exception) =>
        Error.Create(exception.Code, exception.Message);
}
