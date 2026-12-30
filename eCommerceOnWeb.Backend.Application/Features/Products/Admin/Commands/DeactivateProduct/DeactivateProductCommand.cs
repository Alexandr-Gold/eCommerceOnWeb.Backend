using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeactivateProduct;

public sealed record DeactivateProductCommand(
    Guid ProductId) : IRequest<Result>;
