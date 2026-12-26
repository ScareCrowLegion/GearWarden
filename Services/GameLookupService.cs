using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace GearWarden.Services;

public enum ArmoryRoleFilter
{
    All,
    Tank,
    Healer,
    DPS,
    Crafter,
    Gatherer
}

public sealed class GameLookupService
{
    private readonly ITextureProvider textureProvider;
    private readonly IPlayerState playerState;
    private readonly ExcelSheet<Item>? itemSheet;
    private readonly ExcelSheet<ClassJob>? classJobSheet;
    private readonly ExcelSheet<Materia>? materiaSheet;

    public GameLookupService(IDataManager dataManager, ITextureProvider textureProvider, IPlayerState playerState)
    {
        this.textureProvider = textureProvider;
        this.playerState = playerState;
        itemSheet = dataManager.GetExcelSheet<Item>();
        classJobSheet = dataManager.GetExcelSheet<ClassJob>();
        materiaSheet = dataManager.GetExcelSheet<Materia>();
    }

    public static (uint BaseId, bool IsHq) NormalizeItemId(uint rawItemId)
    {
        const uint hqOffset = 1_000_000;
        return rawItemId >= hqOffset
            ? (rawItemId - hqOffset, true)
            : (rawItemId, false);
    }

    public string GetItemName(uint rawItemId, bool includeHqTag = true)
    {
        if (rawItemId == 0)
            return "Empty";

        var (baseId, isHq) = NormalizeItemId(rawItemId);
        var row = itemSheet?.GetRowOrDefault(baseId);
        var name = row?.Name.ToString() ?? $"Item #{baseId}";
        return includeHqTag && isHq ? $"{name} (HQ)" : name;
    }

    private static int GetSlotOccupancy(EquipSlotCategory slots, int slotIndex)
    {
        return slotIndex switch
        {
            0 => slots.MainHand,
            1 => slots.OffHand,
            2 => slots.Head,
            3 => slots.Body,
            4 => slots.Gloves,
            6 => slots.Legs,
            7 => slots.Feet,
            8 => slots.Ears,
            9 => slots.Neck,
            10 => slots.Wrists,
            11 => slots.FingerR,
            12 => slots.FingerL,
            13 => slots.SoulCrystal,
            _ => 0
        };
    }

    private static bool IsSlotCompatible(EquipSlotCategory slots, int slotIndex)
    {
        return GetSlotOccupancy(slots, slotIndex) > 0
            && (slotIndex != 1 || slots.MainHand == 0);
    }

    public bool UsesOrBlocksOtherSlots(uint rawItemId, int equippedSlot, int otherSlot)
    {
        if (rawItemId == 0 || equippedSlot == otherSlot)
            return false;

        if ((equippedSlot is 11 or 12) &&
            (otherSlot is 11 or 12))
            return false;

        var (baseId, _) = NormalizeItemId(rawItemId);

        var slots = itemSheet?.GetRowOrDefault(baseId)?
            .EquipSlotCategory.ValueNullable;

        return slots.HasValue
            && GetSlotOccupancy(slots.Value, otherSlot) != 0;

    }

    private static bool IsJobCompatible(ClassJobCategory jobs, byte classJobId)
    {
        return classJobId switch
        {
            1 => jobs.GLA,
            2 => jobs.PGL,
            3 => jobs.MRD,
            4 => jobs.LNC,
            5 => jobs.ARC,
            6 => jobs.CNJ,
            7 => jobs.THM,
            8 => jobs.CRP,
            9 => jobs.BSM,
            10 => jobs.ARM,
            11 => jobs.GSM,
            12 => jobs.LTW,
            13 => jobs.WVR,
            14 => jobs.ALC,
            15 => jobs.CUL,
            16 => jobs.MIN,
            17 => jobs.BTN,
            18 => jobs.FSH,
            19 => jobs.PLD,
            20 => jobs.MNK,
            21 => jobs.WAR,
            22 => jobs.DRG,
            23 => jobs.BRD,
            24 => jobs.WHM,
            25 => jobs.BLM,
            26 => jobs.ACN,
            27 => jobs.SMN,
            28 => jobs.SCH,
            29 => jobs.ROG,
            30 => jobs.NIN,
            31 => jobs.MCH,
            32 => jobs.DRK,
            33 => jobs.AST,
            34 => jobs.SAM,
            35 => jobs.RDM,
            36 => jobs.BLU,
            37 => jobs.GNB,
            38 => jobs.DNC,
            39 => jobs.RPR,
            40 => jobs.SGE,
            41 => jobs.VPR,
            42 => jobs.PCT,
            _ => false
        };
    }

    public bool CanJobEquipInSlot(uint rawItemId, byte classJobId, int slotIndex)
    {
        if (rawItemId == 0 || classJobId == 0)
            return false;

        var (baseId, _) = NormalizeItemId(rawItemId);
        var item = itemSheet?.GetRowOrDefault(baseId);

        if (!item.HasValue)
            return false;

        var jobs = item.Value.ClassJobCategory.ValueNullable;
        var slots = item.Value.EquipSlotCategory.ValueNullable;

        if (!jobs.HasValue || !slots.HasValue)
            return false;

        return IsJobCompatible(jobs.Value, classJobId)
            && IsSlotCompatible(slots.Value, slotIndex);
    }

    public uint GetItemIconId(uint rawItemId)
    {
        if (rawItemId == 0)
            return 0;

        var (baseId, _) = NormalizeItemId(rawItemId);
        return itemSheet?.GetRowOrDefault(baseId)?.Icon ?? 0;
    }

    public uint GetItemLevel(uint rawItemId)
    {
        if (rawItemId == 0)
            return 0;

        var (baseId, _) = NormalizeItemId(rawItemId);
        return itemSheet?.GetRowOrDefault(baseId)?.LevelItem.RowId ?? 0;
    }

    public int GetRequiredEquipLevel(uint rawItemId)
    {
        if (rawItemId == 0)
            return 0;

        var (baseId, _) = NormalizeItemId(rawItemId);

        return itemSheet?.GetRowOrDefault(baseId)?.LevelEquip ?? 0;
    }

    public bool IsUniqueItem(uint rawItemId)
    {
        if (rawItemId == 0)
            return false;

        var (baseId, _) = NormalizeItemId(rawItemId);

        return itemSheet?.GetRowOrDefault(baseId)?.IsUnique ?? false;
    }

    public string GetJobAbbreviation(byte classJobId)
        => classJobSheet?.GetRowOrDefault(classJobId)?.Abbreviation.ToString() ?? "???";

    public string GetJobName(byte classJobId)
    {
        var raw = classJobSheet?.GetRowOrDefault(classJobId)?.Name.ToString();
        return string.IsNullOrWhiteSpace(raw)
            ? $"Job #{classJobId}"
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(raw);
    }

    public int GetJobLevel(byte classJobId)
    {
        if (!playerState.IsLoaded)
            return 0;

        var job = classJobSheet?.GetRowOrDefault(classJobId);

        if (!job.HasValue || classJobId == 0)
            return 0;

        return playerState.GetClassJobLevel(job.Value);
    }

    public uint GetJobIconId(byte classJobId)
        => classJobId == 0 ? 0u : 62100u + classJobId;

    public ArmoryRoleFilter GetJobRole(byte classJobId)
    {
        if (classJobId is >= 8 and <= 15)
            return ArmoryRoleFilter.Crafter;
        if (classJobId is >= 16 and <= 18)
            return ArmoryRoleFilter.Gatherer;

        var role = classJobSheet?.GetRowOrDefault(classJobId)?.Role ?? 0;
        return role switch
        {
            1 => ArmoryRoleFilter.Tank,
            4 => ArmoryRoleFilter.Healer,
            2 or 3 => ArmoryRoleFilter.DPS,
            _ => ArmoryRoleFilter.DPS
        };
    }

    public string GetMateriaName(ushort materiaId, byte grade)
    {
        if (materiaId == 0)
            return string.Empty;

        var matRow = materiaSheet?.GetRowOrDefault(materiaId);
        if (matRow.HasValue && grade < matRow.Value.Item.Count)
        {
            var itemRow = matRow.Value.Item[grade].ValueNullable;
            if (itemRow.HasValue && !string.IsNullOrWhiteSpace(itemRow.Value.Name.ToString()))
                return itemRow.Value.Name.ToString();
        }

        return $"Materia #{materiaId} (Grade {grade + 1})";
    }

    public void DrawIcon(uint iconId, Vector2 size)
    {
        if (iconId == 0)
        {
            ImGui.Dummy(size);
            return;
        }

        var texture = textureProvider.GetFromGameIcon(new GameIconLookup(iconId));
        if (texture.TryGetWrap(out var wrap, out _))
            ImGui.Image(wrap.Handle, size);
        else
            ImGui.Dummy(size);
    }
}
