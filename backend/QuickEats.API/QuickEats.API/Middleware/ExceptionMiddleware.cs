using System.Net;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuickEats.API.Exceptions;
using QuickEats.API.Responses;

namespace QuickEats.API.Middleware
{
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
                _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
                if (context.Response.HasStarted)
                {
                    _logger.LogWarning("Response has already started; skipping JSON error body.");
                    return;
                }
                await HandleExceptionAsync(context, ex);
            }
        }

        private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var (statusCode, message) = MapException(exception);

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)statusCode;

            var response = new ApiErrorResponse
            {
                Message = message
            };

            var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            await context.Response.WriteAsync(json);
        }

        public static (HttpStatusCode StatusCode, string Message) MapException(Exception exception)
        {
            return exception switch
            {
                BadRequestException ex =>
                    (HttpStatusCode.BadRequest, ex.Message),

                UnauthorizedAppException ex =>
                    (HttpStatusCode.Unauthorized, ex.Message),

                ForbiddenException ex =>
                    (HttpStatusCode.Forbidden, ex.Message),

                NotFoundException ex =>
                    (HttpStatusCode.NotFound, ex.Message),

                ArgumentException =>
                    (HttpStatusCode.BadRequest, "Invalid request parameters."),

                InvalidOperationException =>
                    (HttpStatusCode.Conflict, "The requested operation could not be completed due to a conflict."),

                DbUpdateConcurrencyException =>
                    (HttpStatusCode.Conflict, "The record was modified by another operation. Please refresh and try again."),

                DbUpdateException dbEx when dbEx.InnerException is SqlException sqlEx =>
                    ClassifySqlErrorNumber(sqlEx.Number)
                    ?? (HttpStatusCode.InternalServerError, "A database error occurred while saving changes."),

                DbUpdateException =>
                    (HttpStatusCode.InternalServerError, "A database error occurred while saving changes."),

                _ =>
                    (HttpStatusCode.InternalServerError, "An unexpected error occurred. Please try again later.")
            };
        }

        public static (HttpStatusCode StatusCode, string Message)? ClassifySqlErrorNumber(int sqlErrorNumber)
        {
            return sqlErrorNumber switch
            {
                2601 or 2627 =>
                    (HttpStatusCode.Conflict, "A record with the same unique value already exists."),

                547 =>
                    (HttpStatusCode.Conflict, "Cannot complete this operation because the record is referenced by other data."),

                _ => null
            };
        }
    }
}
