using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace eCommerceOnWeb.Backend.WebApi.Common.Exceptions;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // FIX: response уже начался — нельзя дописать ProblemDetails.
        // ASP.NET Core — сам (обрыв connection, клиент видит network error).
        if (httpContext.Response.HasStarted)
        {
            _logger.LogError(
                exception,
                "Исключение после начала ответа: {Path}",
                httpContext.Request.Path);

            return false;
        }

        switch (exception)
        {
            case OperationCanceledException:
                _logger.LogInformation(
                    "Запрос к {Path} был отменен пользователем.",
                    httpContext.Request.Path);
                return true;   // не пишем в отменённый response

            case ValidationException:
                _logger.LogWarning(
                    "Ошибка валидации запроса для {Path}",
                    httpContext.Request.Path);
                break;

            case DomainException:
                _logger.LogWarning(
                    "Нарушение бизнес-правила при обработке {Path}",
                    httpContext.Request.Path);
                break;

            default:
                _logger.LogError(
                    exception,
                    "Необработанная ошибка при выполнении запроса {Path}",
                    httpContext.Request.Path);
                break;
        }

        ProblemDetails problemDetails = exception switch
        {
            ValidationException v => CreateValidationProblem(v),
            DomainException d => CreateDomainProblem(d),
            DbUpdateConcurrencyException => CreateConcurrencyProblem(),
            DbUpdateException db => CreateDatabaseProblem(),
            _ => CreateInternalServerProblem()
        };

        // FIX: W3C trace ID (Activity) — сопоставимо с Jaeger / App Insights.
        // Fallback — httpContext.TraceIdentifier (ASP.NET per-request).
        problemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? httpContext.TraceIdentifier;

        httpContext.Response.StatusCode =
            problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            problemDetails.GetType(),
            cancellationToken);

        return true;
    }

    // ──────────────────────────────────────────────────────────────
    // ProblemDetails factories
    // ──────────────────────────────────────────────────────────────

    private static ProblemDetails CreateValidationProblem(ValidationException exception)
    {
        return new ValidationProblemDetails(
            new Dictionary<string, string[]>(exception.Errors))
        {
            Title = "Validation failed.",
            Status = StatusCodes.Status400BadRequest
        };
    }

    /// <summary>
    /// DomainException — бизнес-инвариант. 422 (не 400) — ADR-0002.
    /// errorCode = exception.Code ("Products.Terminal", "Products.Deleted", ...)
    /// — единый формат с ApiControllerBase.HandleResult.
    /// </summary>
    private static ProblemDetails CreateDomainProblem(DomainException exception)
    {
        return new ProblemDetails
        {
            Title = "Business rule violation.",
            Detail = exception.Message,
            Status = StatusCodes.Status422UnprocessableEntity,
            Extensions =
            {
                ["errorCode"] = exception.Code
            }
        };
    }

    private static ProblemDetails CreateConcurrencyProblem()
    {
        return new ProblemDetails
        {
            Title = "Concurrency conflict.",
            Detail = "Данные были изменены другим пользователем. Обновите и повторите.",
            Status = StatusCodes.Status409Conflict
        };
    }

    /// <summary>
    /// DbUpdateException — fallback, когда handler забыл catch.
    ///
    /// NB: разбор constraint names — в Application (IDbConstraintViolationDetector),
    /// НЕ здесь. WebApi не должен знать про Postgres / "IX_products_sku".
    /// Все handlers ловят DbUpdateException → Result.Failure(ProductErrors.*).
    /// Сюда доходит только "забытый" catch → generic 500.
    /// </summary>
    private static ProblemDetails CreateDatabaseProblem()
    {
        return new ProblemDetails
        {
            Title = "Database update failed.",
            Detail = "Во время обработки запроса произошла внутренняя ошибка сервера.",
            Status = StatusCodes.Status500InternalServerError
        };
    }

    private static ProblemDetails CreateInternalServerProblem()
    {
        return new ProblemDetails
        {
            Title = "Internal server error.",
            Status = StatusCodes.Status500InternalServerError
        };
    }
}
