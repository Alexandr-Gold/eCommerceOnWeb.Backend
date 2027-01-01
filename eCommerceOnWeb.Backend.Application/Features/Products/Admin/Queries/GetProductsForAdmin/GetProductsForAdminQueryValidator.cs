using FluentValidation;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;

internal sealed class GetProductsForAdminQueryValidator
    : AbstractValidator<GetProductsForAdminQuery>
{
    public GetProductsForAdminQueryValidator()
    {
        // PageIndex / PageSize — опциональны. null → handler подставит
        // default (1 / 10). Если клиент явно передал 0 / -1 / 101 — 400.

        RuleFor(x => x.PageIndex)
            .GreaterThanOrEqualTo(1)
            .When(x => x.PageIndex.HasValue)
            .WithMessage("Номер страницы должен быть >= 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .When(x => x.PageSize.HasValue)
            .WithMessage("Размер страницы должен быть от 1 до 100.");

        // CategoryId / BrandId — Guid.Empty (00000000-...) — валидный Guid,
        // но не «отсутствует» (отсутствие — null). Явный Guid.Empty — ошибка.

        RuleFor(x => x.CategoryId)
            .NotEqual(Guid.Empty)
            .When(x => x.CategoryId.HasValue)
            .WithMessage("CategoryId не может быть пустым GUID.");

        RuleFor(x => x.BrandId)
            .NotEqual(Guid.Empty)
            .When(x => x.BrandId.HasValue)
            .WithMessage("BrandId не может быть пустым GUID.");

        // Status — enum из whitelist.

        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status.HasValue)
            .WithMessage("Указан неизвестный статус товара.");

        // SearchTerm — ограничение длины (защита от %<10MB>% → OOM на PG).

        RuleFor(x => x.SearchTerm)
            .MaximumLength(200)
            .When(x => !string.IsNullOrEmpty(x.SearchTerm))
            .WithMessage(
            "Строка поиска не может превышать 200 символов.");

        //Filter By Attributes

        RuleFor(x => x.Attributes)
           .Must(attrs => attrs is null || attrs.Count <= 20)
           .WithMessage(
            "Можно указать не более 20 атрибутов в фильтре.");

        RuleForEach(x => x.Attributes)
            .Must(kvp => !string.IsNullOrWhiteSpace(kvp.Key))
            .WithMessage(
            "Ключ атрибута не может быть пустым.");

        RuleForEach(x => x.Attributes)
            .Must(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
            .WithMessage(
            "Значение атрибута не может быть пустым.");

        RuleForEach(x => x.Attributes)
            .Must(kvp => kvp.Key.Length <= 100 && kvp.Value.Length <= 500)
            .WithMessage(
            "Ключ (до 100) / значение (до 500) атрибута слишком длинные.");
    }
}
