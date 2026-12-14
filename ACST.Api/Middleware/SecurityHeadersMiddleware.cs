namespace ACST.Api.Middleware;

public sealed class SecurityHeadersMiddleware
{
    public const string CorrelationIdHeaderName = "X-Correlation-ID";
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Extract incoming correlation ID or generate a new GUID
        string correlationId;
        if (context.Request.Headers.TryGetValue(CorrelationIdHeaderName, out var existingId) && !string.IsNullOrWhiteSpace(existingId))
        {
            correlationId = existingId.ToString().Trim();
        }
        else
        {
            correlationId = Guid.NewGuid().ToString("D");
        }

        context.TraceIdentifier = correlationId;

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers[CorrelationIdHeaderName] = correlationId;
            headers["X-App-Name"] = "ChrononAttendanceTracker";
            headers["X-Executed-At"] = DateTime.UtcNow.ToString("O");
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["X-XSS-Protection"] = "1; mode=block";
            return Task.CompletedTask;
        });

        await _next(context);
    }
}
