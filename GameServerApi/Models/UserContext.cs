using Microsoft.EntityFrameworkCore;

namespace GameServerApi.Models;

public class UserContext : DbContext
{
    public UserContext(DbContextOptions<UserContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
        {
            options.UseSqlite("Data Source=User.db");
        }
    }

    public DbSet<User> Users { get; set; } = null!;
}