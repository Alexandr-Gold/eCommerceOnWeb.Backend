using FluentValidation;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.AddProductImage;

internal sealed class AddProductImageValidator : AbstractValidator<AddProductImageCommand>
{
    public AddProductImageValidator()
    {
        RuleFor(x => x.ProductId)
           .NotEmpty()
           .WithMessage("Идентификатор товара обязателен.");

        RuleFor(x => x.StorageKey)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Storage Key изображения обязателен.")
            .MaximumLength(1000)
            .WithMessage("Storage Key не должен превышать 1000 символов.");

        RuleFor(x => x.AltText)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Alt-текст изображения обязателен.")
            .MaximumLength(250)
            .WithMessage("Alt-текст не должен превышать 250 символов.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Порядок отображения не может быть отрицательным.");
    }
}

//RuleFor(x => x.ProductId)
//    .NotEmpty();

//RuleFor(x => x.StorageKey)
//    .NotEmpty()
//    .MaximumLength(1000);

//RuleFor(x => x.AltText)
//    .NotEmpty()
//    .MaximumLength(250);

//RuleFor(x => x.DisplayOrder)
//    .GreaterThanOrEqualTo(0);
//    }
//}
