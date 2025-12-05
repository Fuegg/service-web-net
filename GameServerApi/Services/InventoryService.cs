using GameServerApi.Models;
using System;

public class InventoryService
{
    private readonly InventoryContext _inventory;
    
    public InventoryService(InventoryContext inventory)
    {
        _inventory = inventory;
    }
}