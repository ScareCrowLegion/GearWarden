using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using GearWarden.Models;
using GearWarden.Services;
using Lumina.Excel.Sheets;

namespace GearWarden.Windows;

public class WarningPopupWindow : Window
{
    private readonly GameLookupService lookupService;
    private readonly Action<int?> onInspectRequested;
    private GearWardenWarningCollection activeWarnings = new();

    public WarningPopupWindow(GameLookupService lookupService, Action<int?> onInspectRequested)
        : base("GearWarden Alert###GearWardenWarningPopup",
            ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.lookupService = lookupService;
        this.onInspectRequested = onInspectRequested;

        Size = new Vector2(460, 290);
        SizeCondition = ImGuiCond.Appearing;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 240),
            MaximumSize = new Vector2(680, 540)
        };
    }

    public void ShowWarnings(GearWardenWarningCollection warnings)
    {
        activeWarnings = warnings;
        IsOpen = true;
    }

    public override void Draw()
    {
        if (activeWarnings.TotalWarnings == 0)
        {
            IsOpen = false;
            return;
        }

        var headerCol = activeWarnings.CriticalCount > 0
            ? new Vector4(1f, 0.35f, 0.35f, 1f)
            : new Vector4(1f, 0.75f, 0.25f, 1f);

        ImGui.TextColored(headerCol, $"GearWarden found {activeWarnings.TotalWarnings} warning(s):");
        ImGui.Separator();
        ImGui.Spacing();

        foreach (var w in activeWarnings.Warnings.Take(5))
        {
            if (w.ItemId.HasValue && w.ItemId.Value != 0)
            {
                var iconId = lookupService.GetItemIconId(w.ItemId.Value);
                lookupService.DrawIcon(iconId, new Vector2(20, 20));
                ImGui.SameLine(0, 6);
            }

            ImGui.TextWrapped(w.Message);
            ImGui.Spacing();
        }

        if (activeWarnings.TotalWarnings > 5)
        {
            int extra = activeWarnings.TotalWarnings - 5;
            ImGui.TextDisabled($"+ {extra} more warning(s)....");
            ImGui.Spacing();
        }

        ImGui.Separator();
        ImGui.Spacing();

        var firstGearsetId = activeWarnings.Warnings
            .FirstOrDefault(w => w.GearsetId.HasValue)?.GearsetId;

        if (ImGui.Button("Inspect in Armory", new Vector2(160, 28)))
        {
            IsOpen = false;
            onInspectRequested(firstGearsetId);
        }

        ImGui.SameLine();

        if (ImGui.Button("Dismiss", new Vector2(100, 28)))
        {
            IsOpen = false;
        }
    }
}
