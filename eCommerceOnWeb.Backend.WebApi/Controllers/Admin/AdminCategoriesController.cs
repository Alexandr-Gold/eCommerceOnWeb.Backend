using eCommerceOnWeb.Backend.Application.Features.Categories.Admin.Commands.CreateCategory;
using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace eCommerceOnWeb.Backend.WebApi.Controllers.Admin;

[Route("api/admin/categories")]
public sealed class AdminCategoriesController : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create(
        [FromBody] CreateCategoryCommand command,
        CancellationToken cancellationToken)
    {
        Result<Guid> result = await Mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return HandleResult(result);   // 409 / 422 / 500 — по Error.Code

        return Created(
            $"/api/admin/categories/{result.Value}",
            new { id = result.Value });
    }
}
