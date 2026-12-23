
namespace GearWarden.Models;

public sealed class SharedGearRequirementModel
{
    public byte GearsetId { get; init; }
    public string GearsetName { get; init; } = string.Empty;
    public byte ClassJobId { get; init; }
    public byte SlotIndex { get; init; }
}
