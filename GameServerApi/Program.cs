using Scalar.AspNetCore;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

namespace GameServerApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddControllers();

        builder.Services.AddDbContext<UserContext>();
        builder.Services.AddDbContext<ProgressionContext>();
        builder.Services.AddDbContext<ItemContext>();
        builder.Services.AddDbContext<InventoryContext>();

        builder.Services.AddSingleton<PasswordService>();

        builder.Services.AddScoped<JwtService>();

        builder.Services.AddOpenApi();

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowAll",
                builder => builder
                    .AllowAnyOrigin()
                    .AllowAnyHeader()
                    .AllowAnyMethod());
        });

        var jwtSection = builder.Configuration.GetSection("Jwt");
        var secret = jwtSection["Secret"];

        if (string.IsNullOrEmpty(secret))
            throw new InvalidOperationException("La clé secrète JWT (Jwt:Secret) n'est pas configurée.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ClockSkew = TimeSpan.FromMinutes(10),      // Tolérance expiration
                    ValidateLifetime = true,                   // Vérifie exp
                    ValidateIssuerSigningKey = true,           // Vérifie signature
                    IssuerSigningKey = key,                    // Clé secrète

                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidIssuer = jwtSection["Issuer"],        // => "Jwt:Issuer"
                    ValidAudience = jwtSection["Audience"],    // => "Jwt:Audience"

                    RoleClaimType = ClaimTypes.Role            // Claim pour les rôles
                };
            });

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseCors("AllowAll");
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }
}
