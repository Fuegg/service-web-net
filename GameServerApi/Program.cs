using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore.Sqlite;
using GameServerApi.Models;
using GameServerApi.Services;

namespace GameServerApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.

        builder.Services.AddControllers();
        builder.Services.AddDbContext<UserContext>();
        builder.Services.AddSingleton<PasswordService>();
        builder.Services.AddOpenApi();

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseAuthorization();
        app.MapControllers();

        app.Run();
    }
}
