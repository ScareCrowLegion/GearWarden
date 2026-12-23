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
    private readonly ExcelSheet<Item>? itemSheet;
    private readonly ExcelSheet<ClassJob>? classJobSheet;
    private readonly ExcelSheet<Materia>? materiaSheet;

    public GameLookupService(IDataManager dataManager, ITextureProvider textureProvider)
    {
        this.textureProvider = textureProvider;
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

    public string GetJobAbbreviation(byte classJobId)
        => classJobSheet?.GetRowOrDefault(classJobId)?.Abbreviation.ToString() ?? "???";

    public string GetJobName(byte classJobId)
    {
        var raw = classJobSheet?.GetRowOrDefault(classJobId)?.Name.ToString();
        return string.IsNullOrWhiteSpace(raw)
            ? $"Job #{classJobId}"
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(raw);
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
