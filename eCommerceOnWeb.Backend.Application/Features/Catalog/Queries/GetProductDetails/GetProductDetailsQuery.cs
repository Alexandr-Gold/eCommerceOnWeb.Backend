using eCommerceOnWeb.Backend.Domain.Common;
using MediatR;

namespace eCommerceOnWeb.Backend.Application.Features.Catalog.Queries.GetProductDetails;

public record GetProductDetailsQuery(Guid Id) :
    IRequest<Result<ProductDetailsDto>>;
