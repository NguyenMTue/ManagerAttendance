using System.Net;
using System.Text.Json;
using ManagerAttendance.Common;

namespace ManagerAttendance.Middlewares;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext httpContext)
    {
        try
        {
            await _next(httpContext);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An unhandled exception occurred during HTTP request execution: {Path}", httpContext.Request.Path);
            await HandleExceptionAsync(httpContext, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var statusCode = exception switch
        {
            AccountLockedException => HttpStatusCode.Locked,
            ForbiddenAccessException => HttpStatusCode.Forbidden,
            UnauthorizedAccessException => HttpStatusCode.Unauthorized,
            ConflictException => HttpStatusCode.Conflict,
            KeyNotFoundException => HttpStatusCode.NotFound,
            ArgumentException or InvalidOperationException => HttpStatusCode.BadRequest,
            _ => HttpStatusCode.InternalServerError
        };

        context.Response.StatusCode = (int)statusCode;

        var message = statusCode == HttpStatusCode.InternalServerError && !_env.IsDevelopment()
            ? "An internal server error occurred."
            : exception.Message;

        var errors = statusCode == HttpStatusCode.InternalServerError && !_env.IsDevelopment()
            ? null
            : new List<string> { exception.InnerException?.Message ?? exception.Message };

        var response = ApiResponse<object>.Fail(message, errors);
        return context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }
}
