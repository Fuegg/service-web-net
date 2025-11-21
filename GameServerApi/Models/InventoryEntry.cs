using System;

namespace GameServerApi.Models;

public record InventoryEntry
{
    public int Id { get; init; }
    public int UserId { get; init; }
    public int ItemId { get; init; }
    public int Quantity { get; init; }

    public InventoryEntry(int id, int userId, int itemId, int quantity)
    {
        Id = id;
        UserId = userId;
        ItemId = itemId;
        Quantity = quantity;
    }
}