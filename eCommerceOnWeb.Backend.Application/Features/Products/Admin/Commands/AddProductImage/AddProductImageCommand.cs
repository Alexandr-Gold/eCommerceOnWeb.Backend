using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.AddProductImage;

public sealed record AddProductImageCommand(
    Guid ProductId,
    string StorageKey,
    string AltText,
    int DisplayOrder,
    bool IsMain) : IRequest<Result<Guid>>;
