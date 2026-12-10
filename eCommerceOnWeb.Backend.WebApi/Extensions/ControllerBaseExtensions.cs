using eCommerceOnWeb.Backend.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace eCommerceOnWeb.Backend.WebApi.Extensions;

public static class ControllerBaseExtensions
{
    public static ObjectResult ToProblemDetails(
        this Error error,
        int statusCode,
        ControllerBase controller)
    {
        ProblemDetails problem = new()
        {
            Status = statusCode,
            Title = error.Code,
            Detail = error.Message,
            Instance =
                $"{controller.Request.Method} {controller.Request.Path}",
            Extensions =
            {
                ["errorCode"] = error.Code,
                ["traceId"] =
                    Activity.Current?.Id
                    ?? controller.HttpContext.TraceIdentifier
            }
        };

        return new ObjectResult(problem)
        {
            StatusCode = statusCode
        };
    }
}
