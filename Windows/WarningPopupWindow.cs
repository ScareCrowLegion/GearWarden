using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using GearWarden.Models;
using GearWarden.Services;

namespace GearWarden.Windows;

public class WarningPopupWindow : Window
{
    private readonly GameLookupService lookupService;
    private readonly Action<int?> onInspectRequested;
    private List<GearWardenWarningModel> activeWarnings = [];
    private int equippedGearsetId = -1;

    public WarningPopupWindow(
        GameLookupService lookupService,
        Action<int?> onInspectRequested)
        : base("GearWarden Alert###GearWardenWarningPopup", ImGuiWindowFlags.None)
    {
        this.lookupService = lookupService;
        this.onInspectRequested = onInspectRequested;

        Size = new Vector2(480, 320);
        SizeCondition = ImGuiCond.Appearing;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(410, 250),
            MaximumSize = new Vector2(680, 560)
        };
    }

    public void ShowWarnings(
        List<GearWardenWarningModel> warnings,
        int currentEquippedGearsetId)
    {
        activeWarnings = warnings;
        equippedGearsetId = currentEquippedGearsetId;
        IsOpen = true;
    }

    public override void Draw()
    {
        if (activeWarnings.Count == 0)
        {
            IsOpen = false;
            return;
        }

        bool hasCritical = activeWarnings.Any(
            w => w.Severity == GearWardenWarningSeverity.Critical);

        var headerCol = hasCritical
            ? new Vector4(1f, 0.35f, 0.35f, 1f)
            : new Vector4(1f, 0.75f, 0.25f, 1f);

        ImGui.TextColored(
            headerCol,
            $"GearWarden found {activeWarnings.Count} warning(s):");
        ImGui.Separator();

        float footerHeight = 42f;
        ImGui.BeginChild("PopupWarningList", new Vector2(0, -footerHeight), false);

        // Group warnings by GearsetId, putting the currently equipped set first
        var groups = activeWarnings
            .GroupBy(w => w.GearsetId)
            .OrderByDescending(g => g.Key == equippedGearsetId)
            .ThenBy(g => g.Key ?? int.MaxValue);

        foreach (var group in groups)
        {
            int? gsId = group.Key;
            bool isEquipped = gsId.HasValue && gsId.Value == equippedGearsetId;
            string groupTitle = gsId.HasValue
                ? group.First().GearsetName ?? $"Gearset #{gsId.Value + 1}"
                : "General / Bag Equipment";

            if (isEquipped)
                groupTitle += " [Equipped]";

            // Group Header Row + Per-Gearset Inspect Button
            if (isEquipped)
                ImGui.TextColored(
                    ImGui.GetStyle().Colors[(int)ImGuiCol.CheckMark],
                    groupTitle);
            else
                ImGui.Text(groupTitle);

            if (gsId.HasValue)
            {
                ImGui.SameLine(ImGui.GetContentRegionAvail().X - 70f);
                if (ImGui.SmallButton($"Inspect##pop_{gsId.Value}"))
                {
                    IsOpen = false;
                    onInspectRequested(gsId.Value);
                }
            }

            ImGui.Separator();

            foreach (var w in group)
            {
                if (w.ItemId.HasValue && w.ItemId.Value != 0)
                {
                    var iconId = lookupService.GetItemIconId(w.ItemId.Value);
                    lookupService.DrawIcon(iconId, new Vector2(20, 20));
                    ImGui.SameLine(0, 8);
                }

                ImGui.TextWrapped(FormatWarningMessage(w));
                ImGui.Spacing();
            }

            ImGui.Spacing();
        }

        ImGui.EndChild();

        ImGui.Separator();
        ImGui.Spacing();

        if (ImGui.Button("Open GearWarden", new Vector2(150, 28)))
        {
            IsOpen = false;
            onInspectRequested(null);
        }

        ImGui.SameLine();

        if (ImGui.Button("Dismiss", new Vector2(100, 28)))
        {
            IsOpen = false;
        }
    }

    private string FormatWarningMessage(GearWardenWarningModel w)
    {
        if (w.ItemId.HasValue && w.ItemId.Value != 0)
        {
            string itemName = lookupService.GetItemName(w.ItemId.Value);
            return $"{w.Title}: {itemName}";
        }

        return w.Message;
    }
}
