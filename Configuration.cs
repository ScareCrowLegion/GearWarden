using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace GearWarden;

public enum GearWardenTheme
{
    FollowDalamud = 0,
    GearWardenDark = 1,
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public GearWardenTheme InterfaceTheme { get; set; }
        = GearWardenTheme.FollowDalamud;
    public float LowDurabilityWarningThreshold { get; set; } = 30f;
    public bool WarnAboutLowDurability { get; set; } = true;
    public bool WarnAboutMissingMateria { get; set; } = true;
    public bool EnableWarningPopups { get; set; } = true;
    public bool PopupEquippedGearsetOnly { get; set; } = true;
    public bool ReplaceNativeGearsetWindow { get; set; } = false;
    public bool EnableNativeUpgradeTooltips { get; set; } = false;
    public bool QuickViewPinToRight { get; set; } = true;
    public List<byte> MissingMateriaWarningGearsets { get; set; } = [];
    public bool WarnAboutLowItemLevel { get; set; } = true;
    public Dictionary<byte, short> GearsetTargetItemLevels { get; set; } = [];
    public bool WarnAboutBrokenEquipment { get; set; } = true;
    public bool WarnAboutMissingEquipment { get; set; } = true;

    internal void SwapGearsetRules(byte firstId, byte secondId)
    {
        if (firstId == secondId)
            return;

        bool firstMateria =
            MissingMateriaWarningGearsets.Contains(firstId);
        bool secondMateria =
            MissingMateriaWarningGearsets.Contains(secondId);

        MissingMateriaWarningGearsets.RemoveAll(
            id => id == firstId || id == secondId);

        if (firstMateria)
            MissingMateriaWarningGearsets.Add(secondId);

        if (secondMateria)
            MissingMateriaWarningGearsets.Add(firstId);

        bool firstTarget = GearsetTargetItemLevels.Remove(
            firstId, out var firstLevel);

        bool secondTarget = GearsetTargetItemLevels.Remove(
            secondId, out var secondLevel);

        if (firstTarget)
            GearsetTargetItemLevels[secondId] = firstLevel;

        if (secondTarget)
            GearsetTargetItemLevels[firstId] = secondLevel;

        Save();
    }

    internal void RemoveGearsetRules(byte gearsetId)
    {
        bool changed = MissingMateriaWarningGearsets.RemoveAll(id => id == gearsetId) > 0;

        changed |= GearsetTargetItemLevels.Remove(gearsetId);

        if (changed)
            Save();
    }
    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
