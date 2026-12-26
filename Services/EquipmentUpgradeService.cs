using GearWarden.Models;
using System.Collections.Generic;
using System.Linq;

namespace GearWarden.Services;

public sealed class EquipmentUpgradeService
{
    private readonly GameLookupService lookupService;

    public EquipmentUpgradeService(GameLookupService lookupService)
    {
        this.lookupService = lookupService;
    }

    private bool IsBasicCandidate(InventoryItemModel candidate, byte classJobId, int slotIndex, uint currentItemLevel, int jobLevel)
    {
        if (!candidate.IsEquipment || candidate.ItemId == 0)
            return false;

        if (candidate.Quantity <= 0 || candidate.Condition == 0)
            return false;

        if (!lookupService.CanJobEquipInSlot(candidate.ItemId, classJobId, slotIndex))
            return false;

        var requiredLevel = lookupService.GetRequiredEquipLevel(candidate.ItemId);

        if (requiredLevel <= 0 || requiredLevel > jobLevel)
            return false;

        return lookupService.GetItemLevel(candidate.ItemId)
            > currentItemLevel;
    }

    private static bool IsReservedForOtherSlot(InventoryItemModel candidate, int slotIndex, IEnumerable<GearsetEquipmentStatusModel> comparison)
    {
        return comparison.Any(status =>
              status.SlotIndex != slotIndex &&
              status.SourceContainerType == candidate.ContainerType &&
              status.SourceInventorySlot == candidate.InventorySlot);
    }

    private bool HasUniqueConflict(InventoryItemModel candidate, GearsetModel gearset, int slotIndex)
    {
        if (!lookupService.IsUniqueItem(candidate.ItemId))
            return false;

        var (baseId, _) = GameLookupService.NormalizeItemId(candidate.ItemId);

        return gearset.Items.Any(item => item.SlotIndex != slotIndex &&
            item.ItemId != 0 &&
            GameLookupService.NormalizeItemId(item.ItemId).BaseId == baseId);
    }

    private bool HasSlotConflict(InventoryItemModel candidate, GearsetModel gearset, int slotIndex)
    {
        return gearset.Items.Any(item =>
            item.ItemId != 0 &&
            item.SlotIndex != slotIndex &&
            item.SlotIndex != 5 &&
            (
                lookupService.UsesOrBlocksOtherSlots(
                    candidate.ItemId, slotIndex, item.SlotIndex)
                ||
                lookupService.UsesOrBlocksOtherSlots(
                    item.ItemId, item.SlotIndex, slotIndex)
                ));
    }

    public InventoryItemModel? FindBestUpgrade(GearsetModel gearset, int slotIndex, GearWardenDataSnapshot snapshot, IEnumerable<GearsetEquipmentStatusModel> comparison)
    {
        if (!gearset.Exists || slotIndex is 5 or 13)
            return null;

        var currentItem = gearset.Items.FirstOrDefault(
            item => item.SlotIndex == slotIndex);

        if (currentItem == null || currentItem.ItemId == 0)
            return null;

        var currentItemLevel = lookupService.GetItemLevel(
            currentItem.ItemId);

        var jobLevel = lookupService.GetJobLevel(gearset.ClassJobId);

        if (currentItemLevel == 0 || jobLevel <= 0)
            return null;

        return snapshot.Inventory.Items
            .Where(item => IsBasicCandidate(
                item, gearset.ClassJobId, slotIndex,
                currentItemLevel, jobLevel))
            .Where(item => !IsReservedForOtherSlot(
                item, slotIndex, comparison))
            .Where(item => !HasUniqueConflict(
                item, gearset, slotIndex))
            .Where(item => !HasSlotConflict(
                item, gearset, slotIndex))
            .OrderByDescending(item => lookupService.GetItemLevel(item.ItemId))
            .ThenByDescending(item => item.IsHq)
            .ThenByDescending(item => item.Condition)
            .FirstOrDefault();
    }
}
