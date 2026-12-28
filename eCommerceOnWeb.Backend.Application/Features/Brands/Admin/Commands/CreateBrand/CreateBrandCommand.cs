using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Brands.Admin.Commands.CreateBrand;

/// <summary>
/// Команда создания бренда.
///
/// MVP: Name + Slug + optional Description — всё, что умеет Brand.Create
/// (+ UpdateDescription). LogoStorageKey / DisplayOrder / IsActive —
/// отдельными командами (UpdateBrand, SetBrandLogo и т.д.).
/// </summary>
public sealed record CreateBrandCommand(
    string Name,
    string Slug,
    string? Description = null) : IRequest<Result<Guid>>;
