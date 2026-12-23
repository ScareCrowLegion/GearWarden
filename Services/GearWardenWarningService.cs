using GearWarden.Models;
using System.Linq;

namespace GearWarden.Services;

public sealed class GearWardenWarningService
{
    public GearWardenWarningCollection GetDurabilityWarnings(
        GearWardenDataSnapshot snapshot,
        Configuration configuration)
    {
        var warnings = new GearWardenWarningCollection();

        var equipmentItems = snapshot.EquippedItems
            .Concat(snapshot.Inventory.Items)
            .Where(item => item.IsEquipment)
            .DistinctBy(item => (item.ContainerType, item.InventorySlot))
            .ToList();

        if (configuration.WarnAboutBrokenEquipment)
        {
            var brokenItems = durabilityService.GetBrokenItems(equipmentItems);

            foreach (var item in brokenItems)
            {
                warnings.Warnings.Add(new GearWardenWarningModel
                {
                    Type = GearWardenWarningType.BrokenEquipment,
                    Severity = GearWardenWarningSeverity.Critical,
                    Title = "Broken Equipment",
                    Message = $"An equipment item has broken (Item ID: {item.ItemId}).",
                    ItemId = item.ItemId,
                    ContainerType = item.ContainerType,
                    InventorySlot = item.InventorySlot
                });
            }
        }

        if (configuration.WarnAboutLowDurability)
        {
            var lowDurabilityItems = durabilityService.GetItemsBelowWarningThreshold(
                equipmentItems,
                configuration.LowDurabilityWarningThreshold);

            foreach (var item in lowDurabilityItems)
            {
                var percentage = durabilityService.GetDurabilityPercentage(item);

                warnings.Warnings.Add(new GearWardenWarningModel
                {
                    Type = GearWardenWarningType.LowDurability,
                    Severity = GearWardenWarningSeverity.Warning,
                    Title = "Low Durability",
                    Message = $"An equipment item is at {percentage:F1}% durability (Item ID: {item.ItemId}).",
                    ItemId = item.ItemId,
                    DurabilityPercentage = percentage,
                    ContainerType = item.ContainerType,
                    InventorySlot = item.InventorySlot
                });
            }
        }

        return warnings;
    }

    public GearWardenWarningCollection GetMissingEquipmentWarnings(GearWardenDataSnapshot snapshot, Configuration configuration)
    {
        var warnings = new GearWardenWarningCollection();

        if (!configuration.WarnAboutMissingEquipment)
            return warnings;

        foreach (var gearset in snapshot.Gearsets)
        {
            if (!gearset.Exists)
                continue;

            var equipmentStatuses = comparisonService.CompareGearset(gearset, snapshot);

            foreach (var status in equipmentStatuses)
            {
                if (status.Availability != GearsetItemAvailability.Missing)
                    continue;

                warnings.Warnings.Add(new GearWardenWarningModel
                {
                    Type = GearWardenWarningType.MissingEquipment,
                    Severity = GearWardenWarningSeverity.Warning,
                    Title = "Missing Equipment",
                    Message = $"{gearset.Name} is missing equipment in slot {status.SlotIndex} (Item ID: {status.RequiredItemId}).",
                    GearsetId = gearset.Id,
                    GearsetName = gearset.Name,
                    ItemId = status.RequiredItemId,
                    SlotIndex = status.SlotIndex
                });
            }
        }

        return warnings;
    }

    public GearWardenWarningCollection GetMissingMateriaWarnings(GearWardenDataSnapshot snapshot, Configuration configuration)
    {
        var warnings = new GearWardenWarningCollection();

        if (!configuration.WarnAboutMissingMateria)
            return warnings;

        foreach (var gearset in snapshot.Gearsets)
        {
            if (!gearset.Exists)
                continue;

            if (!configuration.MissingMateriaWarningGearsets.Contains(gearset.Id))
                continue;

            foreach (var item in gearset.Items)
            {
                if (item.ItemId == 0 || item.MateriaSlotCount == 0)
                    continue;

                var filledSlots = item.MateriaIds
                    .Take(item.MateriaSlotCount)
                    .Count(materiaId => materiaId != 0);
                var missingSlots = item.MateriaSlotCount - filledSlots;

                if (missingSlots <= 0)
                    continue;

                warnings.Warnings.Add(new GearWardenWarningModel
                {
                    Type = GearWardenWarningType.MissingMateria,
                    Severity = GearWardenWarningSeverity.Information,
                    Title = "Missing Materia",
                    Message = $"{gearset.Name} has {missingSlots} empty materia slot(s) in equipment slot {item.SlotIndex}.",
                    GearsetId = gearset.Id,
                    GearsetName = gearset.Name,
                    ItemId = item.ItemId,
                    SlotIndex = item.SlotIndex
                });
            }
        }

        return warnings;
    }

    public GearWardenWarningCollection GetLowItemLevelWarnings(GearWardenDataSnapshot snapshot, Configuration configuration)
    {
        var warnings = new GearWardenWarningCollection();

        if (!configuration.WarnAboutLowItemLevel)
            return warnings;

        foreach (var gearset in snapshot.Gearsets)
        {
            if (!gearset.Exists)
                continue;

            if (!configuration.GearsetTargetItemLevels.TryGetValue(
                gearset.Id, out var targetItemLevel))
                continue;

            if (targetItemLevel <= 0 || gearset.ItemLevel <= 0 || gearset.ItemLevel >= targetItemLevel)
                continue;

            warnings.Warnings.Add(new GearWardenWarningModel
            {
                Type = GearWardenWarningType.LowItemLevel,
                Severity = GearWardenWarningSeverity.Warning,
                Title = "Low Item Level",
                Message = $"{gearset.Name} is item level {gearset.ItemLevel}, below its target of {targetItemLevel}.",
                GearsetId = gearset.Id,
                GearsetName = gearset.Name
            });
        }

        return warnings;
    }

    public GearWardenWarningCollection GetAllWarnings(GearWardenDataSnapshot snapshot, Configuration configuration)
    {
        var warnings = new GearWardenWarningCollection();

        var durabilityWarnings = GetDurabilityWarnings(snapshot, configuration);
        var missingEquipmentWarnings = GetMissingEquipmentWarnings(snapshot, configuration);
        var missingMateriaWarnings = GetMissingMateriaWarnings(snapshot, configuration);
        var lowItemLevelWarnings = GetLowItemLevelWarnings(snapshot, configuration);

        warnings.Warnings.AddRange(durabilityWarnings.Warnings);
        warnings.Warnings.AddRange(missingEquipmentWarnings.Warnings);
        warnings.Warnings.AddRange(missingMateriaWarnings.Warnings);
        warnings.Warnings.AddRange(lowItemLevelWarnings.Warnings);

        return warnings;
    }

    private readonly EquipmentDurabilityService durabilityService;

    private readonly GearsetComparisonService comparisonService;

    public GearWardenWarningService(EquipmentDurabilityService durabilityService, GearsetComparisonService comparisonService)
    {
        this.durabilityService = durabilityService;
        this.comparisonService = comparisonService;
    }
}
