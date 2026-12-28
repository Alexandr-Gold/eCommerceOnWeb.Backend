using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using FluentValidation;
using System.Text.RegularExpressions;

namespace eCommerceOnWeb.Backend.Application.Features.Brands.Admin.Commands.CreateBrand;

public sealed class CreateBrandCommandValidator
    : AbstractValidator<CreateBrandCommand>
{
    private static readonly Regex SlugRegex =
        new(@"^[a-z0-9]+(?:-[a-z0-9]+)*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public CreateBrandCommandValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Название бренда обязательно.")
            .MaximumLength(BrandConstraints.NameMaxLength)
            .WithMessage(
                $"Название бренда не должно превышать " +
                $"{BrandConstraints.NameMaxLength} символов.");

        RuleFor(x => x.Slug)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Slug бренда обязателен.")
            .MaximumLength(BrandConstraints.SlugMaxLength)
            .WithMessage(
                $"Slug бренда не должен превышать " +
                $"{BrandConstraints.SlugMaxLength} символов.")
            .Must(BeValidSlug)
            .WithMessage(
                "Slug может содержать только латинские буквы, цифры и " +
                "одиночные дефисы (например, 'apple', 'samsung').");

        RuleFor(x => x.Description)
            .MaximumLength(BrandConstraints.DescriptionMaxLength)
            .WithMessage(
                $"Описание бренда не должно превышать " +
                $"{BrandConstraints.DescriptionMaxLength} символов.");
    }

    // Толерантно к регистру и пробелам — нормализуем и проверяем.
    // "Apple" / "  Apple  " — валидны (Brand.Create нормализует в "apple").
    // "apple inc" / "-apple" / "apple--inc" — невалидны.
    private static bool BeValidSlug(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return false;

        string normalized = slug.Trim().ToLowerInvariant();

        return SlugRegex.IsMatch(normalized);
    }
}
