using Microsoft.EntityFrameworkCore;

namespace GameServerApi.Models;

public class ItemContext : DbContext
{
    public ItemContext(DbContextOptions<ItemContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
        {
            options.UseSqlite("Data Source=Item.db");
        }
    }

    public DbSet<Item> Items { get; set; } = null!;
}