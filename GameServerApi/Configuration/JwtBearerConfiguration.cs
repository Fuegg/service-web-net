using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using System.Text.Json;
using System.Threading.Tasks;
using GameServerApi.Models;

namespace GameServerApi.Configuration
{
    public static class JwtBearerConfiguration
    {
        public static JwtBearerEvents CreateEvents()
        {
            return new JwtBearerEvents
            {
                OnChallenge = OnChallengeHandler,
                OnForbidden = OnForbiddenHandler
            };
        }

        private static Task OnChallengeHandler(JwtBearerChallengeContext context)
        {
            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            
            var error = new ErrorResponse(
                "Vous devez être authentifié pour accéder à cette ressource",
                "UNAUTHORIZED"
            );
            
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };
            
            return context.Response.WriteAsync(JsonSerializer.Serialize(error, options));
        }

        private static Task OnForbiddenHandler(ForbiddenContext context)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            
            var error = new ErrorResponse(
                "Vous n'avez pas les droits nécessaires pour effectuer cette action",
                "FORBIDDEN"
            );
            
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };
            
            return context.Response.WriteAsync(JsonSerializer.Serialize(error, options));
        }
    }
}
