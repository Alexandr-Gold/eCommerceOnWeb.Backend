using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.ActivateProduct;

public sealed record ActivateProductCommand(
    Guid ProductId) : IRequest<Result>;
