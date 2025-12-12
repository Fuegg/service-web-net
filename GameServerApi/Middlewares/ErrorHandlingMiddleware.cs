using System;
using System.Text.Json;
using System.Threading.Tasks;
using GameServerApi.Exceptions;
using GameServerApi.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace GameServerApi.Middlewares
{
    public class ErrorHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ErrorHandlingMiddleware> _logger;

        public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (GameException ge)
            {
                _logger.LogWarning(ge, "Handled GameException: {Code}", ge.Code);
                await HandleGameExceptionAsync(context, ge);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception");
                await HandleUnknownExceptionAsync(context, ex);
            }
        }

        private static Task WriteJsonResponseAsync(HttpContext context, int statusCode, ErrorResponse error)
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            var payload = JsonSerializer.Serialize(error, options);
            return context.Response.WriteAsync(payload);
        }

        private Task HandleGameExceptionAsync(HttpContext context, GameException ex)
        {
            var error = new ErrorResponse(ex.Message, ex.Code);
            return WriteJsonResponseAsync(context, ex.StatusCode, error);
        }

        private Task HandleUnknownExceptionAsync(HttpContext context, Exception _)
        {
            var error = new ErrorResponse("Internal server error", "INTERNAL_SERVER_ERROR");
            return WriteJsonResponseAsync(context, StatusCodes.Status500InternalServerError, error);
        }
    }

    public static class ErrorHandlingMiddlewareExtensions
    {
        public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
            => app.UseMiddleware<ErrorHandlingMiddleware>();
    }
}