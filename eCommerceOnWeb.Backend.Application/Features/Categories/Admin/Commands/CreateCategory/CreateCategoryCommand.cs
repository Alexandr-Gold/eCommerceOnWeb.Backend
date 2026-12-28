using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Categories.Admin.Commands.CreateCategory;

/// <summary>
/// Команда создания категории каталога.
///
/// MVP: Name + Slug + optional Description — всё, что умеет Category.Create
/// (+ UpdateDescription). ParentCategoryId / DisplayOrder / ImageStorageKey —
/// отдельными командами (UpdateCategory, SetCategoryImage и т.д.).
/// </summary>
public sealed record CreateCategoryCommand(
    string Name,
    string Slug,
    string? Description = null) : IRequest<Result<Guid>>;
