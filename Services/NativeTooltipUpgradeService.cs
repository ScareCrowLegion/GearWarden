using GearWarden.Models;
using System.Collections.Generic;
using System.Linq;

namespace GearWarden.Services;

public sealed class NativeTooltipUpgradeService
{
    private readonly GameLookupService lookupService;
    private readonly EquipmentUpgradeService upgradeService;
    private readonly GearsetComparisonService comparisonService = new();
    private GearWardenDataSnapshot? cachedSnapshot;
    private readonly Dictionary<uint, IReadOnlyList<NativeTooltipUpgradeModel>>
        itemCache = new();
    private readonly Dictionary<byte, Dictionary<byte, InventoryItemModel>>
        gearsetCache = new();
    public bool HasSnapshot => cachedSnapshot is not null;

    public void UpdateSnapshot(GearWardenDataSnapshot snapshot)
    {
        cachedSnapshot = snapshot;

        itemCache.Clear();
        gearsetCache.Clear();
    }

    public void InvalidateSnapshot()
    {
        cachedSnapshot = null;

        itemCache.Clear();
        gearsetCache.Clear();
    }

    public IReadOnlyList<NativeTooltipUpgradeModel> GetUpgrades(uint hoveredItemId)
    {
        if (cachedSnapshot is not { } snapshot || hoveredItemId == 0)
            return [];

        if (itemCache.TryGetValue(hoveredItemId, out var cached))
            return cached;

        var results = FindUpgrades(hoveredItemId, snapshot);

        if (results.Count == 0)
            results = FindReverseUpgrades(hoveredItemId, snapshot);

        itemCache[hoveredItemId] = results;

        return results;
    }

    public NativeTooltipUpgradeService(GameLookupService lookupService, EquipmentUpgradeService upgradeService)
    {
        this.lookupService = lookupService;
        this.upgradeService = upgradeService;
    }

    private Dictionary<byte, InventoryItemModel> GetGearsetRecommendations(GearsetModel gearset, GearWardenDataSnapshot snapshot)
    {
        if (!gearsetCache.TryGetValue(gearset.Id, out var upgrades))
        {
            var comparison = comparisonService.CompareGearset(
                gearset, snapshot);

            upgrades = upgradeService.FindGearsetUpgrades(
                gearset, snapshot, comparison);

            gearsetCache[gearset.Id] = upgrades;
        }

        return upgrades;
    }

    public IReadOnlyList<NativeTooltipUpgradeModel> FindUpgrades(uint hoveredItemId, GearWardenDataSnapshot snapshot)
    {
        var results = new List<NativeTooltipUpgradeModel>();

        bool isOwnedEquipment = snapshot.Inventory.Items
            .Concat(snapshot.EquippedItems)
            .Any(item => item.ItemId == hoveredItemId &&
                         item.IsEquipment &&
                         item.Quantity > 0);

        if (!isOwnedEquipment)
            return results;

        foreach (var gearset in snapshot.Gearsets.Where(gs => gs.Exists))
        {
            var matchingSlots = gearset.Items
                .Where(item => item.ItemId == hoveredItemId &&
                       item.SlotIndex is not (5 or 13))
                .ToList();

            if (matchingSlots.Count == 0)
                continue;

            var upgrades = GetGearsetRecommendations(gearset, snapshot);

            foreach (var slot in matchingSlots)
            {
                if (!upgrades.TryGetValue(slot.SlotIndex, out var upgrade))
                    continue;

                results.Add(new NativeTooltipUpgradeModel(gearset.Id, gearset.Name, gearset.ClassJobId, slot.SlotIndex, slot.ItemId, lookupService.GetItemLevel(slot.ItemId), upgrade, lookupService.GetItemLevel(upgrade.ItemId)));
            }
        }

        return results
            .OrderByDescending(result => result.ItemLevelGain)
            .ToList();
    }

    private IReadOnlyList<NativeTooltipUpgradeModel> FindReverseUpgrades(uint hoveredItemId,
    GearWardenDataSnapshot snapshot)
    {
        var results = new List<NativeTooltipUpgradeModel>();

        bool isOwnedEquipment = snapshot.Inventory.Items.Any(
            item => item.ItemId == hoveredItemId &&
                    item.IsEquipment &&
                    item.Quantity > 0);

        if (!isOwnedEquipment)
            return results;

        foreach (var gearset in snapshot.Gearsets.Where(gs => gs.Exists))
        {
            var upgrades = GetGearsetRecommendations(gearset, snapshot);

            foreach (var entry in upgrades)
            {
                if (entry.Value.ItemId != hoveredItemId)
                    continue;

                var currentItem = gearset.Items.FirstOrDefault(
                    item => item.SlotIndex == entry.Key);

                if (currentItem is null)
                    continue;

                results.Add(new NativeTooltipUpgradeModel(
                    gearset.Id,
                    gearset.Name,
                    gearset.ClassJobId,
                    entry.Key,
                    currentItem.ItemId,
                    lookupService.GetItemLevel(currentItem.ItemId),
                    entry.Value,
                    lookupService.GetItemLevel(entry.Value.ItemId)));
            }
        }

        return results
            .OrderByDescending(result => result.ItemLevelGain)
            .ToList();
    }
}
