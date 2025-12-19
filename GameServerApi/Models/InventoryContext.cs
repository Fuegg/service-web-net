using Microsoft.EntityFrameworkCore;

namespace GameServerApi.Models;

public class InventoryContext : DbContext
{
    public InventoryContext(DbContextOptions<InventoryContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
        {
            options.UseSqlite("Data Source=Inventories.db");
        }
    }

    public DbSet<InventoryEntry> Inventories { get; set; } = null!;
}