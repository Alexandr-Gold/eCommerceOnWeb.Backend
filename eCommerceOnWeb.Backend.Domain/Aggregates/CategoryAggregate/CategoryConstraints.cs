/// <summary>
/// Ограничения длины полей Category — используется FluentValidation-валидатором
/// команд и (в будущем) доменными Normalize-методами.
/// Совпадают с EF-конфигурацией (CategoryConfiguration: Name 150, Slug 160, Description 1000).
/// </summary>
public static class CategoryConstraints
{
    public const int NameMaxLength = 150;
    public const int SlugMaxLength = 160;
    public const int DescriptionMaxLength = 1000;
}
