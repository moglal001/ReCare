using System.Net;
using System.Text.Json;
using UsedMedicalDevicesMarketplace.DTOs;

namespace UsedMedicalDevicesMarketplace.Middleware;

/// <summary>Global exception handler. Every error leaves the API in the same
/// ApiResponse envelope: InvalidOperationException -&gt; 409 Conflict (invalid
/// state transition / duplicate), KeyNotFoundException -&gt; 404 Not Found,
/// UnauthorizedAccessException -&gt; 401 Unauthorized, anything else -&gt; 500.</summary>
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while handling {Method} {Path}.",
                context.Request.Method, context.Request.Path);

            var (statusCode, message) = ex switch
            {
                InvalidOperationException => (HttpStatusCode.Conflict, ex.Message),
                KeyNotFoundException => (HttpStatusCode.NotFound, ex.Message),
                UnauthorizedAccessException => (HttpStatusCode.Unauthorized, ex.Message),
                _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred.")
            };

            context.Response.StatusCode = (int)statusCode;
            context.Response.ContentType = "application/json";
            var payload = JsonSerializer.Serialize(ApiResponse<object>.Fail(message));
            await context.Response.WriteAsync(payload);
        }
    }
}
