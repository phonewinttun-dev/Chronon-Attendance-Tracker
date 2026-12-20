using System.Net;

namespace ACST.Api.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger,
    IWebHostEnvironment env)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[GlobalExceptionMiddleware] An unhandled exception occurred. CorrelationId: {CorrelationId}", context.TraceIdentifier);
            await HandleExceptionAsync(context, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            logger.LogWarning("[GlobalExceptionMiddleware] Response has already started. Cannot write error JSON.");
            return Task.CompletedTask;
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        var response = new
        {
            isSuccess = false,
            statusCode = context.Response.StatusCode,
            message = "Internal Server Error.",
            detailed = env.IsDevelopment() ? exception.Message : null,
            correlationId = context.TraceIdentifier
        };

        return context.Response.WriteAsJsonAsync(response);
    }
}
