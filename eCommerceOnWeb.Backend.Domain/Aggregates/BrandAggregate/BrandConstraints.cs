namespace eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;

/// <summary>
/// Ограничения длины полей Brand — используется FluentValidation-валидатором
/// команд. Совпадают с EF-конфигурацией
/// (BrandConfiguration: Name 150, Slug 160, Description 1000).
/// </summary>
public static class BrandConstraints
{
    public const int NameMaxLength = 150;
    public const int SlugMaxLength = 160;
    public const int DescriptionMaxLength = 1000;
}
