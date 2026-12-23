using System.Collections.Generic;
using System.Linq;

namespace GearWarden.Models;

public sealed class SharedGearModel
{
    public uint ItemId { get; init; }

    public List<SharedGearRequirementModel> Requirements { get; init; } = [];

    public List<InventoryItemModel> AvailableCopies { get; init; } = [];

    public int RequiredCount => Requirements
        .GroupBy(requirements => requirements.GearsetId)
        .Select(group => group.Count())
        .DefaultIfEmpty(0)
        .Max();

    public int AvailableCount => AvailableCopies.Count;

    public bool IsMissing => AvailableCount == 0;

    public bool HasConflict => RequiredCount > AvailableCount;
}
