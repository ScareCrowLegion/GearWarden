using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using System;
using System.Collections.Generic;
using GearWarden.Models;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;


namespace GearWarden.Services;

public sealed unsafe class GearsetReaderService
{
    private readonly IDataManager dataManager;

    private readonly IPluginLog log;

    private readonly Lumina.Excel.ExcelSheet<Item> itemSheet;

    private byte GetMateriaSlotCount(uint itemId)
    {
        if (itemId == 0)
            return 0;

        const uint hqItemOffset = 1_000_000;

        if (itemId >= hqItemOffset)
            itemId -= hqItemOffset;

        var itemData = itemSheet?.GetRowOrDefault(itemId);

        return itemData.HasValue
            ? itemData.Value.MateriaSlotCount
            : (byte)0;
    }

    public GearsetReaderService(IDataManager dataManager, IPluginLog log)
    {
        this.dataManager = dataManager;
        this.log = log;
        try
        {
            itemSheet = dataManager.GetExcelSheet<Item>();
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to load the Lumina Item Excel sheet. Gearset materia-slot lookups cannot continue.");
            throw;
        }
    }

    public bool IsAvailable()
    {
        return RaptureGearsetModule.Instance() != null;
    }

    public unsafe RaptureGearsetModule.GearsetEntry* GetGearsetEntry(int index)
    {
        var module = RaptureGearsetModule.Instance();

        if (module == null || index < 0 || index >= 100)
            return null;

        return module->GetGearset(index);
    }

    public bool IsGearsetValid(int index)
    {
        var entry = GetGearsetEntry(index);

        if (entry == null)
            return false;

        return (entry->Flags & RaptureGearsetModule.GearsetFlag.Exists) != 0;
    }

    public GearsetModel? GetGearsetModel(int index)
    {
        var entry = GetGearsetEntry(index);

        if (entry == null || !IsGearsetValid(index))
            return null;

        var items = new List<GearsetItemModel>(14);

        for (var i = 0; i < 14; i++)
        {
            var sourceItem = entry->GetItem(
                (RaptureGearsetModule.GearsetItemIndex)i);

            items.Add(new GearsetItemModel
            {
                SlotIndex = (byte)i,
                ItemId = sourceItem.ItemId,
                MateriaSlotCount = GetMateriaSlotCount(sourceItem.ItemId),
                GlamourId = sourceItem.GlamourId,
                Stain0Id = sourceItem.Stain0Id,
                Stain1Id = sourceItem.Stain1Id,
                MateriaIds = sourceItem.Materia.ToArray(),
                MateriaGrades = sourceItem.MateriaGrades.ToArray(),

                IsMissing = (sourceItem.Flags &
                    RaptureGearsetModule.GearsetItemFlag.ItemMissing) != 0,

                ColorDiffers = (sourceItem.Flags &
                    RaptureGearsetModule.GearsetItemFlag.ColorDiffers) != 0,

                MateriaDiffers = (sourceItem.Flags &
                    RaptureGearsetModule.GearsetItemFlag.MateriaDiffers) != 0,

                AppearanceDiffers = (sourceItem.Flags &
                    RaptureGearsetModule.GearsetItemFlag.AppearanceDiffers) != 0
            });
        }

        return new GearsetModel
        {
            Id = (byte)index,
            Name = entry->NameString,
            ClassJobId = entry->ClassJob,
            ItemLevel = entry->ItemLevel,
            Exists = (entry->Flags &
                RaptureGearsetModule.GearsetFlag.Exists) != 0,
            MainHandMissing = (entry->Flags &
                RaptureGearsetModule.GearsetFlag.MainHandMissing) != 0,
            Items = items
        };
    }

    public List<GearsetModel> GetAllGearsets()
    {
        var gearsets = new List<GearsetModel>();

        if (!IsAvailable())
            return gearsets;

        for (var i = 0; i < 100; i++)
        {
            var gearset = GetGearsetModel(i);

            if (gearset is not null)
                gearsets.Add(gearset);
        }

        return gearsets;
    }

    public int? GetSavedGearsetFingerprint()
    {
        var module = RaptureGearsetModule.Instance();

        if (module == null)
            return null;

        var hash = new HashCode();

        for (var index = 0; index < 100; index++)
        {
            var entry = module->GetGearset(index);

            if (entry == null ||
                (entry->Flags & RaptureGearsetModule.GearsetFlag.Exists) == 0)
                continue;

            hash.Add(index);
            hash.Add(entry->NameString);
            hash.Add(entry->ClassJob);
            hash.Add(entry->ItemLevel);

            for (var slot = 0; slot < 14; slot++)
            {
                var item = entry->GetItem(
                    (RaptureGearsetModule.GearsetItemIndex)slot);

                hash.Add(item.ItemId);
                hash.Add(item.GlamourId);
                hash.Add(item.Stain0Id);
                hash.Add(item.Stain1Id);

                foreach (var materiaId in item.Materia)
                    hash.Add(materiaId);

                foreach (var materiaGrade in item.MateriaGrades)
                    hash.Add(materiaGrade);
            }
        }

        return hash.ToHashCode();
    }

    public void EquipGearset(int index)
    {
        var module = RaptureGearsetModule.Instance();
        if (module != null && IsGearsetValid(index))
            module->EquipGearset(index);
    }

    public void UpdateGearset(int index)
    {
        var module = RaptureGearsetModule.Instance();
        if (module != null && IsGearsetValid(index))
            module->UpdateGearset(index);
    }

    public int CurrentGearsetIndex
    {
        get
        {
            var module = RaptureGearsetModule.Instance();
            return module != null ? module->CurrentGearsetIndex : -1;
        }
    }
}
