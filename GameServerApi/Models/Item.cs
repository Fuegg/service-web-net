using System;

namespace GameServerApi.Models;

public record Item
{
    public int Id { get; init; }
    public string Name { get; init; }
    public int Price { get; init; }
    public int MaxQuantity { get; init; }
    public int ClickValue { get; init; }

    public int TotalClickValue { get; init; }

    public Item(int id, string name, int price, int maxQuantity, int clickValue, int totalClickValue)
    {
        Id = id;
        Name = name;
        Price = price;
        MaxQuantity = maxQuantity;
        ClickValue = clickValue;
        TotalClickValue = totalClickValue;
    }
}