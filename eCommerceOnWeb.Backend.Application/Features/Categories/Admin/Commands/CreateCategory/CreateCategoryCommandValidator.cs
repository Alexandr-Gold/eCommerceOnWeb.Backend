using FluentValidation;
using System.Text.RegularExpressions;

namespace eCommerceOnWeb.Backend.Application.Features.Categories.Admin.Commands.CreateCategory;

public sealed class CreateCategoryCommandValidator
    : AbstractValidator<CreateCategoryCommand>
{
    private static readonly Regex SlugRegex =
        new(@"^[a-z0-9]+(?:-[a-z0-9]+)*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Название категории обязательно.")
            .MaximumLength(CategoryConstraints.NameMaxLength)
            .WithMessage(
                $"Название категории не должно превышать " +
                $"{CategoryConstraints.NameMaxLength} символов.");

        RuleFor(x => x.Slug)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Slug категории обязателен.")
            .MaximumLength(CategoryConstraints.SlugMaxLength)
            .WithMessage(
                $"Slug категории не должен превышать " +
                $"{CategoryConstraints.SlugMaxLength} символов.")
            .Must(BeValidSlug)
            .WithMessage(
                "Slug может содержать только латинские буквы, цифры и " +
                "одиночные дефисы (например, 'smartphones', 'home-appliances').");

        RuleFor(x => x.Description)
            .MaximumLength(CategoryConstraints.DescriptionMaxLength)
            .WithMessage(
                $"Описание категории не должно превышать " +
                $"{CategoryConstraints.DescriptionMaxLength} символов.");
    }

    // Толерантно к регистру и пробелам — нормализуем и проверяем.
    // "Smartphones" / "  Smartphones  " — валидны (Category.Create нормализует
    // в "smartphones"). "smart phones" / "-smartphones" — невалидны.
    private static bool BeValidSlug(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return false;

        string normalized = slug.Trim().ToLowerInvariant();

        return SlugRegex.IsMatch(normalized);
    }
}
