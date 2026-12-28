using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using GearWarden.Models;
using GearWarden.Services;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Linq;

namespace GearWarden.Windows;

public sealed class NativeTooltipCompanionWindow : Window
{
    private readonly GameLookupService lookupService;
    private bool isReverseLookup;
    private IReadOnlyList<NativeTooltipUpgradeModel>
        recommendations = [];

    public NativeTooltipCompanionWindow(GameLookupService lookupService)
        : base("GearWarden Tooltip###GearWardenNativeTooltipCompanion")
    {
        this.lookupService = lookupService;

        Flags = ImGuiWindowFlags.NoDecoration |
                ImGuiWindowFlags.NoMove |
                ImGuiWindowFlags.NoInputs |
                ImGuiWindowFlags.NoSavedSettings |
                ImGuiWindowFlags.NoFocusOnAppearing;

        ForceMainWindow = true;
        InhibitAtkCollision = false;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        DisableFadeInFadeOut = true;

        Size = new Vector2(320, 125);
        SizeCondition = ImGuiCond.Always;
        PositionCondition = ImGuiCond.Always;
    }

    private int additionalUpgradeCount;

    internal void ShowTooltip(uint hoveredItemId, IReadOnlyList<NativeTooltipUpgradeModel> upgrades, Vector2 tooltipPosition, Vector2 tooltipSize)
    {
        if (upgrades.Count == 0)
        {
            HideTooltip();
            return;
        }

        if (!ReferenceEquals(recommendations, upgrades))
        {
            additionalUpgradeCount = upgrades
                .Select(item => (item.CurrentItemId, item.UpgradeItem.ItemId))
                .Distinct()
                .Count() - 1;
        }

        Size = new Vector2(
            320f,
            additionalUpgradeCount > 0 ? 146f : 125f);

        float scale = ImGuiHelpers.GlobalScale;
        float gap = 4f * scale;

        Vector2 panelSize = Size.GetValueOrDefault() * scale;
        Vector2 screenSize = ImGuiHelpers.MainViewport.Size;

        Vector2 position;

        float belowY = tooltipPosition.Y + tooltipSize.Y + gap;
        float rightX = tooltipPosition.X + tooltipSize.X + gap;
        float leftX = tooltipPosition.X - panelSize.X - gap;
        float aboveY = tooltipPosition.Y - panelSize.Y - gap;

        if (belowY + panelSize.Y <= screenSize.Y)
        {
            position = new Vector2(tooltipPosition.X, belowY);
        }
        else if (rightX + panelSize.X <= screenSize.X)
        {
            position = new Vector2(rightX, tooltipPosition.Y);
        }
        else if (leftX >= 0)
        {
            position = new Vector2(leftX, tooltipPosition.Y);
        }
        else if (aboveY >= 0)
        {
            position = new Vector2(tooltipPosition.X, aboveY);
        }
        else
        {
            HideTooltip();
            return;
        }

        recommendations = upgrades;

        isReverseLookup = upgrades.Count > 0 &&
        upgrades[0].UpgradeItem.ItemId == hoveredItemId;

        Position = new Vector2(
            Math.Clamp(position.X, 0f,
                Math.Max(0f, screenSize.X - panelSize.X)),
            Math.Clamp(position.Y, 0f,
                Math.Max(0f, screenSize.Y - panelSize.Y)));

        IsOpen = true;
    }

    internal void HideTooltip()
    {
        IsOpen = false;
    }

    public override void Draw()
    {
        if (recommendations.Count == 0)
            return;

        var upgrade = recommendations[0];

        ImGui.TextColored(
            new Vector4(0.45f, 0.9f, 0.5f, 1f),
            isReverseLookup
                ? "▲ Recommended Upgrade"
                : "▲ Potential Upgrade");

        ImGui.Separator();

        var displayItemId = isReverseLookup
            ? upgrade.CurrentItemId
            : upgrade.UpgradeItem.ItemId;

        var displayName = lookupService.GetItemName(displayItemId);

        lookupService.DrawIcon(
            lookupService.GetItemIconId(displayItemId),
            new Vector2(36, 36));

        ImGui.SameLine(0f, 6f);
        ImGui.BeginGroup();

        ImGui.TextWrapped(
            isReverseLookup
                ? $"Replaces: {displayName}"
                : displayName);

        ImGui.Text(
            $"i{upgrade.CurrentItemLevel} → i{upgrade.UpgradeItemLevel} " +
            $"(+{upgrade.ItemLevelGain})");

        ImGui.EndGroup();

        if (!isReverseLookup)
        {
            var location = upgrade.UpgradeItem.ContainerType.ToString()
                .StartsWith("Armory", System.StringComparison.Ordinal)
                ? "Armoury Chest"
                : "Inventory";

            ImGui.TextDisabled($"Location: {location}");
        }

        var affectedGearsets = recommendations
        .Where(item =>
            item.CurrentItemId == upgrade.CurrentItemId &&
            item.UpgradeItem.ItemId == upgrade.UpgradeItem.ItemId)
        .GroupBy(item => item.GearsetId)
        .Select(group => group.First().GearsetName)
        .ToList();

        var gearsetNames = string.Join(", ", affectedGearsets.Take(2));

        if (affectedGearsets.Count > 2)
            gearsetNames += $" +{affectedGearsets.Count - 2}";

        ImGui.TextDisabled($"For: {gearsetNames}");

        if (additionalUpgradeCount > 0)
        {
            ImGui.TextColored(
                new Vector4(0.45f, 0.9f, 0.5f, 1f),
                additionalUpgradeCount == 1
                    ? "+1 other upgrade option"
                    : $"+{additionalUpgradeCount} other upgrade options");
        }
    }
}
