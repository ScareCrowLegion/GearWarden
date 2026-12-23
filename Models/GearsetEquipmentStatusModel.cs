using Dalamud.Game.Inventory;

namespace GearWarden.Models;

public enum GearsetItemAvailability
{
    NotApplicable,
    Equipped,
    EquippedElsewhere,
    ArmoryChest,
    MainInventory,
    Missing
}

public sealed class GearsetEquipmentStatusModel
{
    public byte SlotIndex { get; init; }
    public uint RequiredItemId { get; init; }
    public GearsetItemAvailability Availability { get; init; }
    public GameInventoryType? SourceContainerType { get; init; }
    public uint? SourceInventorySlot { get; init; }

    public bool IsAvailable =>
        Availability != GearsetItemAvailability.Missing &&
        Availability != GearsetItemAvailability.NotApplicable;
}
