using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Security.Claims;
using GameServerApi.Models;
using GameServerApi.Services;
using GameServerApi.Middlewares;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using GameServerApi.Hubs;

namespace GameServerApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers();

        builder.Services.AddDbContext<UserContext>();
        builder.Services.AddDbContext<ProgressionContext>();
        builder.Services.AddDbContext<ItemContext>();
        builder.Services.AddDbContext<InventoryContext>();

        builder.Services.AddSingleton<PasswordService>();
        builder.Services.AddSingleton<IUserTrackerService, UserTrackerService>();
        builder.Services.AddScoped<JwtService>();
        builder.Services.AddScoped<UserService>();
        builder.Services.AddScoped<InventoryService>();
        builder.Services.AddScoped<GameService>();
        builder.Services.AddHostedService<PassiveIncomeService>();


        builder.Services.AddOpenApi();
        builder.Services.AddSignalR();
        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                policy.SetIsOriginAllowed(origin => true) // Allow any origin
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials(); // SignalR requires credentials
            });
        });

        // JWT Authentication
        var jwtSecret = builder.Configuration["Jwt:Secret"];
        var jwtIssuer = builder.Configuration["Jwt:Issuer"];
        var jwtAudience = builder.Configuration["Jwt:Audience"];
        

        if (string.IsNullOrEmpty(jwtSecret))
            throw new InvalidOperationException("La cl secrte JWT n'est pas configure dans appsettings.json");

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ClockSkew = TimeSpan.FromMinutes(10),
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAudience = "localhost:5000", // Qui peut utiliser le token ici c'est notre API
                    ValidIssuer = "localhost:5000", // Qui émet le token ici c'est notre API
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                    RoleClaimType = ClaimTypes.Role
                };
                
                options.Events = GameServerApi.Configuration.JwtBearerConfiguration.CreateEvents();
            });

        // Authorization
        builder.Services.AddAuthorization();

        // Rate Limiting
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Politique globale pour tous les utilisateurs
            options.AddFixedWindowLimiter("fixed", limiterOptions =>
            {
                limiterOptions.PermitLimit = 10;
                limiterOptions.Window = TimeSpan.FromSeconds(10);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Politique spécifique pour les clics (8 clics par 1 secondes par utilisateur)
            options.AddPolicy("click-limit", context =>
            {
                var username = context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString();

                return RateLimitPartition.GetFixedWindowLimiter(username, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 8,
                    Window = TimeSpan.FromSeconds(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });

            // Politique par utilisateur pour les autres actions sensibles (achats, etc.)
            options.AddPolicy("user-limit", context =>
            {
                var username = context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString();

                return RateLimitPartition.GetFixedWindowLimiter(username, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromSeconds(10),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });
        });

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseMiddleware<ErrorHandlingMiddleware>();
        app.UseCors();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        
        app.MapHub<ChatHub>("/hub/chat");
        app.MapControllers();

        app.Run();
    }
}
