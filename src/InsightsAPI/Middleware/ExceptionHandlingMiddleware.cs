using InsightsAPI.Models;
using System.Net;

namespace InsightsAPI.Middleware;

/// <summary>
/// Global exception handling middleware
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        _logger.LogError(exception, "Unhandled exception occurred: {Message}", exception.Message);

        var response = new ErrorResponse
        {
            Status = "error",
            Message = "An internal server error occurred",
            Code = "INTERNAL_SERVER_ERROR"
        };

        var statusCode = HttpStatusCode.InternalServerError;

        // Customize response based on exception type
        switch (exception)
        {
            case ArgumentNullException or ArgumentException:
                statusCode = HttpStatusCode.BadRequest;
                response.Code = "BAD_REQUEST";
                response.Message = _environment.IsDevelopment() 
                    ? exception.Message 
                    : "Invalid request parameters";
                break;

            case UnauthorizedAccessException:
                statusCode = HttpStatusCode.Unauthorized;
                response.Code = "UNAUTHORIZED";
                response.Message = "Unauthorized access";
                break;

            case KeyNotFoundException:
                statusCode = HttpStatusCode.NotFound;
                response.Code = "NOT_FOUND";
                response.Message = "Resource not found";
                break;

            case InvalidOperationException:
                statusCode = HttpStatusCode.BadRequest;
                response.Code = "INVALID_OPERATION";
                response.Message = _environment.IsDevelopment() 
                    ? exception.Message 
                    : "Invalid operation";
                break;

            case TimeoutException:
                statusCode = HttpStatusCode.RequestTimeout;
                response.Code = "TIMEOUT";
                response.Message = "Request timeout";
                break;

            default:
                // For production, don't expose internal error details
                if (_environment.IsDevelopment())
                {
                    response.Message = exception.Message;
                }
                break;
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        await context.Response.WriteAsJsonAsync(response);
    }
}
