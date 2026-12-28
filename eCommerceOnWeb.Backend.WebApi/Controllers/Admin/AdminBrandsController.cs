using eCommerceOnWeb.Backend.Application.Features.Brands.Admin.Commands.CreateBrand;
using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Admin;

[Route("api/admin/brands")]
public sealed class AdminBrandsController : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create(
        [FromBody] CreateBrandCommand command,
        CancellationToken cancellationToken)
    {
        Result<Guid> result = await Mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return HandleResult(result);   // 409 / 422 / 500 — по Error.Code

        return Created(
            $"/api/admin/brands/{result.Value}",
            new { id = result.Value });
    }
}
