using Dalamud.Game.Inventory;


namespace GearWarden.Models;

public enum GearWardenWarningType
{
    BrokenEquipment,
    LowDurability,
    MissingEquipment,
    MissingMateria,
    LowItemLevel
}

public enum GearWardenWarningSeverity
{
    Information,
    Warning,
    Critical
}

public sealed class GearWardenWarningModel
{
    public GearWardenWarningType Type { get; init; }

    public GearWardenWarningSeverity Severity { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public byte? GearsetId { get; init; }

    public string? GearsetName { get; init; }

    public uint? ItemId { get; init; }

    public GameInventoryType? ContainerType { get; init; }

    public uint? InventorySlot { get; init; }

    public byte? SlotIndex { get; init; }

    public float? DurabilityPercentage { get; init; }
}
