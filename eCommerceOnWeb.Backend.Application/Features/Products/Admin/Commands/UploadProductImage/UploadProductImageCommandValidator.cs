using FluentValidation;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
internal sealed class UploadProductImageCommandValidator
    : AbstractValidator<UploadProductImageCommand>
{
    private static readonly HashSet<string> AllowedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/webp", "image/gif"
        };

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif"
        };

    public UploadProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();

        RuleFor(x => x.Content)
            .NotNull()
            .Must(stream => stream.Length <= 5 * 1024 * 1024)
            .WithMessage("Размер файла не должен превышать 5 МБ.");

        RuleFor(x => x.FileName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(255)
            .Must(name => AllowedExtensions.Contains(Path.GetExtension(name)))
            .WithMessage("Расширение файла не поддерживается.");

        RuleFor(x => x.ContentType)
            .Must(ct => !string.IsNullOrEmpty(ct) && AllowedContentTypes.Contains(ct))
            .WithMessage("Неподдерживаемый тип содержимого.");

        RuleFor(x => x.AltText)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(250);

        RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0);
    }
}
