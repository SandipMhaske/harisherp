using Serilog.Context;

namespace HarishERP.Api.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[Header].FirstOrDefault();
        var valid = !string.IsNullOrWhiteSpace(supplied)
            && supplied.Length <= 128
            && supplied.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
        var correlationId = valid ? supplied! : context.TraceIdentifier;

        context.Items["CorrelationId"] = correlationId;
        context.Response.Headers[Header] = correlationId;
        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}
