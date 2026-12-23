using System.Collections.Generic;
using System.Linq;
using GearWarden.Models;

namespace GearWarden.Services;

public sealed class SharedGearService
{
    public List<SharedGearModel> GetSharedGear(GearWardenDataSnapshot snapshot)
    {
        var sharedGear = new List<SharedGearModel>();

        var requirementsByItem = new Dictionary<uint, List<SharedGearRequirementModel>>();

        foreach (var gearset in snapshot.Gearsets)
        {
            if (!gearset.Exists)
                continue;

            foreach (var item in gearset.Items)
            {
                if (item.ItemId == 0 || item.SlotIndex == 5)
                    continue;

                if (!requirementsByItem.TryGetValue(item.ItemId, out var requirements))
                {
                    requirements = [];
                    requirementsByItem[item.ItemId] = requirements;
                }

                requirements.Add(new SharedGearRequirementModel
                {
                    GearsetId = gearset.Id,
                    GearsetName = gearset.Name,
                    ClassJobId = gearset.ClassJobId,
                    SlotIndex = item.SlotIndex
                });
            }
        }

        foreach (var entry in requirementsByItem)
        {
            if (entry.Value.Count < 2)
                continue;

            var availableCopies = snapshot.EquippedItems
                .Concat(snapshot.Inventory.Items)
                .Where(item => item.ItemId == entry.Key)
                .GroupBy(item => (item.ContainerType, item.InventorySlot))
                .Select(group => group.First())
                .ToList();

            sharedGear.Add(new SharedGearModel
            {
                ItemId = entry.Key,
                Requirements = entry.Value,
                AvailableCopies = availableCopies
            });
        }

        return sharedGear;
    }
}
