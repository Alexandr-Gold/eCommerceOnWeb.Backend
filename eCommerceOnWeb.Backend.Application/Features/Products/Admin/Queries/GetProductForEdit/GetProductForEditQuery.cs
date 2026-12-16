using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductForEdit;

/// <summary>
/// Query для admin-формы редактирования товара.
/// Возвращает AdminProductEditDto (без полного списка Images —
/// для галереи отдельный GetProductImagesQuery).
///
/// Admin: IgnoreQueryFilters — видит soft-deleted (форма покажет
/// IsDeleted, но guard в aggregate не даст сохранить).
/// </summary>
public sealed record GetProductForEditQuery(Guid ProductId)
    : IRequest<Result<AdminProductEditDto>>;
