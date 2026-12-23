using System.Collections.Generic;
using System.Linq;
using GearWarden.Models;

namespace GearWarden.Services;

public sealed class EquipmentDurabilityService
{
    public float GetDurabilityPercentage(InventoryItemModel item)
    {
        return item.Condition / 300f;
    }

    public bool IsBroken(InventoryItemModel item)
    {
        return item.Condition == 0;
    }

    public bool IsBelowWarningThreshold(InventoryItemModel item, float warningThreshold)
    {
        if (IsBroken(item))
            return false;

        return GetDurabilityPercentage(item) < warningThreshold;
    }

    public List<InventoryItemModel> GetItemsBelowWarningThreshold(IEnumerable<InventoryItemModel> items,
        float warningThreshold)
    {
        return items
            .Where(item => item.IsEquipment)
            .Where(item => IsBelowWarningThreshold(item, warningThreshold))
            .ToList();
    }

    public List<InventoryItemModel> GetBrokenItems(
        IEnumerable<InventoryItemModel> items)
    {
        return items
            .Where(item => item.IsEquipment)
            .Where(IsBroken)
            .ToList();
    }

    public string GetDurabilityStatus(InventoryItemModel item, float warningThreshold)
    {
        if (IsBroken(item))
            return "Broken";

        if (IsBelowWarningThreshold(item, warningThreshold))
            return "Low Durability";

        return "Good";
    }
}
