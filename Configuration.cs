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
    public List<byte> MissingMateriaWarningGearsets { get; set; } = [];
    public bool WarnAboutLowItemLevel { get; set; } = true;
    public Dictionary<byte, short> GearsetTargetItemLevels { get; set; } = [];
    public bool WarnAboutBrokenEquipment { get; set; } = true;
    public bool WarnAboutMissingEquipment { get; set; } = true;

    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
