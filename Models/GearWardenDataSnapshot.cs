using System;
using System.Collections.Generic;

namespace GearWarden.Models;

public sealed class GearWardenDataSnapshot
{
    public List<GearsetModel> Gearsets { get; init; } = [];

    public List<InventoryItemModel> EquippedItems { get; init; } = [];

    public InventoryModel Inventory { get; init; } = new();

    public int MainInventoryItemCount { get; init; }

    public int ArmoryItemCount { get; init; }

    public DateTime CapturedAt { get; init; }
}
