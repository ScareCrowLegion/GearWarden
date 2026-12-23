using System;
using GearWarden.Models;

namespace GearWarden.Services;

public sealed class GearWardenDataService
{
    private readonly GearsetReaderService gearsetReader;

    private readonly InventoryReaderService inventoryReader;

    public GearWardenDataService(
        GearsetReaderService gearsetReader,
        InventoryReaderService inventoryReader)
    {
        this.gearsetReader = gearsetReader;
        this.inventoryReader = inventoryReader;
    }

    public GearWardenDataSnapshot CaptureSnapshot()
    {
        var mainItems = inventoryReader.GetMainInventoryItems();
        var armoryItems = inventoryReader.GetArmoryItems();
        var equippedItems = inventoryReader.GetEquipedItems();

        var inventory = new InventoryModel();

        inventory.Items.AddRange(mainItems);
        inventory.Items.AddRange(armoryItems);

        return new GearWardenDataSnapshot
        {
            Gearsets = gearsetReader.GetAllGearsets(),
            Inventory = inventory,
            EquippedItems = equippedItems,
            MainInventoryItemCount = mainItems.Count,
            ArmoryItemCount = armoryItems.Count,
            CapturedAt = DateTime.Now
        };
    }
}
