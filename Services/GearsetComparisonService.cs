using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Inventory;
using GearWarden.Models;

namespace GearWarden.Services;

public sealed class GearsetComparisonService
{
    public List<GearsetEquipmentStatusModel> CompareGearset(
        GearsetModel gearset,
        GearWardenDataSnapshot snapshot)
    {
        var results = new List<GearsetEquipmentStatusModel>();

        if (!gearset.Exists)
            return results;

        var usedItems = new HashSet<(GameInventoryType Container, uint Slot)>();

        foreach (var gearsetItem in gearset.Items)
        {
            if (gearsetItem.SlotIndex == 5 || gearsetItem.ItemId == 0)
            {
                results.Add(new GearsetEquipmentStatusModel
                {
                    SlotIndex = gearsetItem.SlotIndex,
                    RequiredItemId = gearsetItem.ItemId,
                    Availability = GearsetItemAvailability.NotApplicable
                });

                continue;
            }

            InventoryItemModel? matchedItem = null;

            // First, check the corresponding equipped slot.
            matchedItem = FindItem(
                snapshot.EquippedItems,
                gearsetItem.ItemId,
                usedItems,
                gearsetItem.SlotIndex);

            // Then check other equipped slots.
            matchedItem ??= FindItem(
                snapshot.EquippedItems,
                gearsetItem.ItemId,
                usedItems);

            // Check the Armory Chest.
            matchedItem ??= FindItem(
                snapshot.Inventory.Items.Where(IsArmoryItem),
                gearsetItem.ItemId,
                usedItems);

            // Finally, check the main inventory.
            matchedItem ??= FindItem(
                snapshot.Inventory.Items.Where(item => !IsArmoryItem(item)),
                gearsetItem.ItemId,
                usedItems);

            if (matchedItem == null)
            {
                results.Add(new GearsetEquipmentStatusModel
                {
                    SlotIndex = gearsetItem.SlotIndex,
                    RequiredItemId = gearsetItem.ItemId,
                    Availability = GearsetItemAvailability.Missing
                });

                continue;
            }

            var availability = matchedItem.ContainerType switch
            {
                GameInventoryType.EquippedItems
                    when matchedItem.InventorySlot == gearsetItem.SlotIndex =>
                    GearsetItemAvailability.Equipped,

                GameInventoryType.EquippedItems =>
                    GearsetItemAvailability.EquippedElsewhere,

                _ when IsArmoryItem(matchedItem) =>
                    GearsetItemAvailability.ArmoryChest,

                _ => GearsetItemAvailability.MainInventory
            };

            results.Add(new GearsetEquipmentStatusModel
            {
                SlotIndex = gearsetItem.SlotIndex,
                RequiredItemId = gearsetItem.ItemId,
                Availability = availability,
                SourceContainerType = matchedItem.ContainerType,
                SourceInventorySlot = matchedItem.InventorySlot
            });
        }

        return results;
    }

    private static InventoryItemModel? FindItem(
        IEnumerable<InventoryItemModel> items,
        uint itemId,
        HashSet<(GameInventoryType Container, uint Slot)> usedItems,
        byte? preferredSlot = null)
    {
        foreach (var item in items)
        {
            if (item.ItemId != itemId)
                continue;

            if (preferredSlot.HasValue &&
                item.InventorySlot != preferredSlot.Value)
                continue;

            var identity = (item.ContainerType, item.InventorySlot);

            if (usedItems.Contains(identity))
                continue;

            usedItems.Add(identity);

            return item;
        }

        return null;
    }

    private static bool IsArmoryItem(InventoryItemModel item)
    {
        return item.ContainerType.ToString().StartsWith(
            "Armory",
            StringComparison.Ordinal);
    }
}
