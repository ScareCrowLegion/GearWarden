using Dalamud.Game.Inventory;

namespace GearWarden.Models;

public sealed class InventoryItemModel
{
    public uint ItemId { get; init; }
    public uint GlamourId { get; init; }
    public GameInventoryType ContainerType { get; init; }
    public uint InventorySlot { get; init; }
    public int Quantity { get; init; }
    public uint Condition { get; init; }
    public bool IsHq { get; init; }
    public bool IsEquipment { get; init; }
    public byte MateriaSlotCount { get; init; }
    public ushort[] MateriaIds { get; init; } = [];
    public byte[] MateriaGrades { get; init; } = [];
}
