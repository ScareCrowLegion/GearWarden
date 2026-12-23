using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using GearWarden.Models;
using Lumina.Excel.Sheets;
using Serilog;

namespace GearWarden.Services;

public sealed class InventoryReaderService
{
    private readonly IGameInventory inventory;

    private readonly Lumina.Excel.ExcelSheet<Item> itemSheet;

    private bool IsEquipment(uint itemId)
    {
        const uint hqItemOffset = 1_000_000;

        if (itemId >= hqItemOffset)
            itemId -= hqItemOffset;

        var itemData = itemSheet.GetRowOrDefault(itemId);

        return itemData.HasValue &&
               itemData.Value.EquipSlotCategory.RowId != 0;
    }

    private byte GetMateriaSlotCount(uint itemId)
    {
        const uint hqItemOffset = 1_000_000;

        if (itemId >= hqItemOffset)
            itemId -= hqItemOffset;

        var itemData = itemSheet.GetRowOrDefault(itemId);

        return itemData.HasValue
            ? itemData.Value.MateriaSlotCount
            : (byte)0;
    }
    
    public InventoryReaderService(IGameInventory inventory, IDataManager dataManager, IPluginLog log)
    {
        this.inventory = inventory;
        try
        {
            itemSheet = dataManager.GetExcelSheet<Item>();
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to load the Lumina Item Excel sheet. Inventory scanning cannot continue.");
            throw;
        }
    }

    public List<InventoryItemModel> GetItems(GameInventoryType containerType)
    {
        var items = new List<InventoryItemModel>();

        var inventoryItems = inventory.GetInventoryItems(containerType);

        foreach (var item in inventoryItems)
        {
            if (item.IsEmpty)
                continue;

            items.Add(new InventoryItemModel
            {
                ItemId = item.ItemId,
                GlamourId = item.GlamourId,
                ContainerType = item.ContainerType,
                InventorySlot = item.InventorySlot,
                Quantity = item.Quantity,
                Condition = item.Condition,
                IsHq = item.IsHq,
                IsEquipment = IsEquipment(item.ItemId),
                MateriaSlotCount = GetMateriaSlotCount(item.ItemId),
                MateriaIds = item.Materia.ToArray(),
                MateriaGrades = item.MateriaGrade.ToArray()
            });
        }

        return items;
    }

    public List<InventoryItemModel> GetMainInventoryItems()
    {
        var items = new List<InventoryItemModel>();

        var containers = new[]
        {
            GameInventoryType.Inventory1,
            GameInventoryType.Inventory2,
            GameInventoryType.Inventory3,
            GameInventoryType.Inventory4
        };

        foreach (var container in containers)
        {
            items.AddRange(GetItems(container));
        }

        return items;
     }

    public List<InventoryItemModel> GetArmoryItems()
    {
        var items = new List<InventoryItemModel>();

        var containers = new[]
        {
            GameInventoryType.ArmoryMainHand,
            GameInventoryType.ArmoryOffHand,
            GameInventoryType.ArmoryHead,
            GameInventoryType.ArmoryBody,
            GameInventoryType.ArmoryHands,
            GameInventoryType.ArmoryWaist,
            GameInventoryType.ArmoryLegs,
            GameInventoryType.ArmoryFeets,
            GameInventoryType.ArmoryEar,
            GameInventoryType.ArmoryNeck,
            GameInventoryType.ArmoryWrist,
            GameInventoryType.ArmoryRings,
            GameInventoryType.ArmorySoulCrystal
        };

        foreach (var container in containers)
        {
            items.AddRange(GetItems(container));
        }

        return items;
    }

    public List<InventoryItemModel> GetEquipedItems()
    {
        return GetItems(GameInventoryType.EquippedItems);
    }

    public InventoryModel GetInventorySnapshot()
    {
        var inventory = new InventoryModel();

        inventory.Items.AddRange(GetMainInventoryItems());
        inventory.Items.AddRange(GetArmoryItems());

        return inventory;
    }
}
