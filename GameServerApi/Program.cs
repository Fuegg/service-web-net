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
        builder.Services.AddDbContext<ProgressionContext>();
        builder.Services.AddDbContext<ItemContext>();
        builder.Services.AddDbContext<InventoryContext>();
        builder.Services.AddSingleton<PasswordService>();
        builder.Services.AddOpenApi();
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowAll", builder => builder.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
        });


        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseCors("AllowAll");
        app.UseAuthorization();
        app.MapControllers();

        app.Run();
    }
}
