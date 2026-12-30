using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.DeleteProduct;

public sealed record DeleteProductCommand(
    Guid ProductId) : IRequest<Result>;
