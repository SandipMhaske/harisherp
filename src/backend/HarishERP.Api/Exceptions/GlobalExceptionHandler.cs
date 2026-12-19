using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Exceptions;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IWebHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var correlationId = context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier;
        logger.LogError(exception, "Unhandled exception. CorrelationId={CorrelationId}", correlationId);

        var status = exception is ArgumentException or FormatException
            ? StatusCodes.Status400BadRequest
            : StatusCodes.Status500InternalServerError;

        var problem = new ProblemDetails
        {
            Status = status,
            Title = status == StatusCodes.Status400BadRequest ? "Invalid request" : "An unexpected error occurred",
            Type = status == StatusCodes.Status400BadRequest
                ? "https://httpstatuses.io/400"
                : "https://httpstatuses.io/500",
            Instance = context.Request.Path
        };
        problem.Extensions["correlationId"] = correlationId;
        if (environment.IsDevelopment()) problem.Detail = exception.Message;

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(
            System.Text.Json.JsonSerializer.Serialize(problem, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            cancellationToken);
        return true;
    }
}
