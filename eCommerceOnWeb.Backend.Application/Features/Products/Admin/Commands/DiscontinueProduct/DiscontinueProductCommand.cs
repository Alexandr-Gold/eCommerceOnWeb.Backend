using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DiscontinueProduct;

public sealed record DiscontinueProductCommand(
    Guid ProductId,
    string? Reason = null) : IRequest<Result>;
