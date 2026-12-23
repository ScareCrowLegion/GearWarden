using System.Collections.Generic;

namespace GearWarden.Models;

public sealed class InventoryModel
{
    public List<InventoryItemModel> Items { get; set; } = [];

    public int TotalItems => Items.Count;
}
