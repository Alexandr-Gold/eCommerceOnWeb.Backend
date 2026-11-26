using FluentValidation;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Queries.GetProducts;

internal sealed class GetProductsWithPaginationQueryValidator
    : AbstractValidator<GetProductsWithPaginationQuery>
{
    private const int MaxPageSize = 100;

    public GetProductsWithPaginationQueryValidator()
    {
        RuleFor(x => x.PageIndex)
            .GreaterThan(0)
            .WithMessage("Номер страницы должен быть больше нуля.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, MaxPageSize)
            .WithMessage($"Размер страницы должен быть от 1 до {MaxPageSize}.");

        RuleFor(x => x.CategoryId)
            .Must(id => id is null || id != Guid.Empty)
            .WithMessage("CategoryId не может быть пустым GUID.");

        RuleFor(x => x.BrandId)
            .Must(id => id is null || id != Guid.Empty)
            .WithMessage("BrandId не может быть пустым GUID.");
    }
}