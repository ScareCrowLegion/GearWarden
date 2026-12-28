using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using GearWarden.Models;
using GearWarden.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using InteropGenerator.Runtime;

namespace GearWarden.Windows;

public class MainWindow : Window
{
    private enum MainSection
    {
        Armory,
        UnusedArmory,
        Overview,
        Warnings,
        SharedGear,
        Settings
    }

    private static readonly string[] SlotNames =
    [
        "Main Hand", "Off Hand", "Head", "Body", "Hands", "Waist",
        "Legs", "Feet", "Earrings", "Necklace", "Wrists",
        "Right Ring", "Left Ring", "Soul Crystal"
    ];

    private static readonly int[] LeftArmorSlots = [2, 3, 4, 6, 7];
    private static readonly int[] RightAccessorySlots = [0, 1, 8, 9, 10, 11, 12];

    private MainSection currentSection = MainSection.Armory;
    private ArmoryRoleFilter roleFilter = ArmoryRoleFilter.All;
    private int selectedGearsetId = -1;
    private GearsetModel? pendingDeleteGearset;
    private string gearsetActionError = string.Empty;
    private string searchFilter = string.Empty;
    private string unusedSearchFilter = string.Empty;
    private string lastNotificationWarningSignature = string.Empty;
    private bool showOnlyWarnedSets = false;

    private readonly GearWardenDataService dataService;
    private readonly GearsetComparisonService comparisonService;
    private readonly EquipmentDurabilityService durabilityService;
    private readonly GearWardenWarningService warningService;
    private readonly SharedGearService sharedGearService;
    private readonly GameLookupService lookupService;
    private readonly EquipmentUpgradeService upgradeService;
    private readonly GearsetActionService gearsetActions;
    private readonly WarningPopupWindow warningPopup;
    private readonly Configuration configuration;
    internal event Action<GearWardenDataSnapshot, GearWardenWarningCollection>? DataRefreshed;

    private GearWardenDataSnapshot? snapshot;
    private List<SharedGearModel> sharedGear = [];
    private readonly Dictionary<byte, Dictionary<byte, InventoryItemModel>>
        upgradeCache = new();
    private GearWardenWarningCollection warnings = new();

    public MainWindow(
        GearWardenDataService dataService,
        GearWardenWarningService warningService,
        SharedGearService sharedGearService,
        GameLookupService lookupService,
        EquipmentUpgradeService upgradeService,
        GearsetActionService gearsetActions,
        WarningPopupWindow warningPopup,
        Configuration configuration)
        : base("GearWarden — Armory###GearWardenMain")
    {
        this.dataService = dataService;
        this.warningService = warningService;
        this.sharedGearService = sharedGearService;
        this.lookupService = lookupService;
        this.upgradeService = upgradeService;
        this.gearsetActions = gearsetActions;
        this.warningPopup = warningPopup;
        this.configuration = configuration;

        comparisonService = new GearsetComparisonService();
        durabilityService = new EquipmentDurabilityService();

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(940, 560),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };
    }

    private void RefreshData()
    {
        var captured = dataService.CaptureSnapshot();
        snapshot = captured;
        upgradeCache.Clear();
        sharedGear = sharedGearService.GetSharedGear(captured);
        warnings = warningService.GetAllWarnings(captured, configuration);

        if (selectedGearsetId == -1 && captured.Gearsets.Count > 0)
            selectedGearsetId = captured.Gearsets[0].Id;

        DataRefreshed?.Invoke(captured, warnings);

        NotifyIfWarningsChanged();
    }

    public override void OnOpen()
    {
        RefreshData();
    }

    public void CheckForWarnings(bool forceNotify = false)
    {
        if (forceNotify)
            lastNotificationWarningSignature = string.Empty;

        RefreshData();
    }

    public void InspectGearsetFromAlert(int? gearsetId)
    {
        IsOpen = true;
        if (gearsetId.HasValue)
        {
            selectedGearsetId = gearsetId.Value;
            currentSection = MainSection.Armory;
        }
        else
        {
            currentSection = MainSection.Warnings;
        }
    }

    private unsafe void NotifyIfWarningsChanged()
    {
        if (IsOpen || !configuration.EnableWarningPopups)
            return;

        if (warnings.TotalWarnings == 0)
        {
            lastNotificationWarningSignature = string.Empty;
            return;
        }

        var module = RaptureGearsetModule.Instance();
        int equippedId = module != null
            ? module->CurrentGearsetIndex
            : -1;

        var relevantWarnings = configuration.PopupEquippedGearsetOnly
            ? warnings.Warnings
              .Where(w => w.GearsetId == equippedId)
              .ToList()
            : warnings.Warnings;

        if (relevantWarnings.Count == 0)
        {
            lastNotificationWarningSignature = string.Empty;
            return;
        }

        var signature = string.Join("|", relevantWarnings.Select
            (w => $"{w.Type}:{w.GearsetId}:{w.ItemId}:{w.Title}"));

        if (signature == lastNotificationWarningSignature)
            return;

        lastNotificationWarningSignature = signature;
        warningPopup.ShowWarnings(relevantWarnings, equippedId);
    }

    public override void Draw()
    {
        if (snapshot is null)
            RefreshData();

        ImGui.BeginChild("GearWardenNavigation", new Vector2(150, 0), true);
        DrawNavigation();
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("GearWardenContent", new Vector2(0, 0), true);

        if (snapshot is null)
        {
            ImGui.TextDisabled("Log in to a character and click Refresh Data.");
            ImGui.EndChild();
            return;
        }

        switch (currentSection)
        {
            case MainSection.Armory:
                DrawArmoryView();
                break;
            case MainSection.UnusedArmory:
                DrawUnusedArmoryView();
                break;
            case MainSection.Overview:
                DrawOverviewView();
                break;
            case MainSection.Warnings:
                DrawWarningsView();
                break;
            case MainSection.SharedGear:
                DrawSharedGearView();
                break;
            case MainSection.Settings:
                DrawSettingsView();
                break;
        }

        ImGui.EndChild();
    }

    private void DrawNavigation()
    {
        ImGui.TextColored(new Vector4(0.45f, 0.85f, 1f, 1f), "GEARWARDEN");
        ImGui.TextDisabled("Armory System");
        ImGui.Separator();
        ImGui.Spacing();

        DrawNavButton("Armory", MainSection.Armory);
        DrawNavButton("Unused Armoury", MainSection.UnusedArmory);
        DrawNavButton("Overview", MainSection.Overview);
        DrawNavButton(warnings.TotalWarnings > 0 ? $"Warnings ({warnings.TotalWarnings})" : "Warnings", MainSection.Warnings);
        DrawNavButton("Shared Gear", MainSection.SharedGear);
        DrawNavButton("Settings", MainSection.Settings);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (ImGui.Button("Native Gearsets", new Vector2(-1, 26)))
        {
            Plugin.AllowNativeGearsetListOnce = true;
            unsafe
            {
                FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentModule.Instance()
                    ->GetAgentByInternalId(FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentId.GearSet)
                    ->Show();
            }
        }

        if (ImGui.Button("Refresh Data", new Vector2(-1, 30)))
            RefreshData();

        if (snapshot != null)
        {
            ImGui.Spacing();
            ImGui.TextDisabled($"Refreshed:\n{snapshot.CapturedAt:T}");
        }
    }

    private void DrawNavButton(string label, MainSection section)
    {
        bool isActive = currentSection == section;
        if (isActive)
        {
            var activeColor = ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive];
                ImGui.PushStyleColor(ImGuiCol.Button, activeColor);
        }

        if (ImGui.Button(label, new Vector2(-1, 30)))
            currentSection = section;

        if (isActive)
            ImGui.PopStyleColor();
    }

    private void DrawArmoryView()
    {
        foreach (ArmoryRoleFilter role in Enum.GetValues<ArmoryRoleFilter>())
        {
            bool active = roleFilter == role;
            if (active)
            {
                var activeColor = ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive];
                ImGui.PushStyleColor(ImGuiCol.Button, activeColor);
            }

            if (ImGui.Button(role.ToString()))
                roleFilter = role;

            if (active)
                ImGui.PopStyleColor();

            ImGui.SameLine();
        }

        ImGui.SetNextItemWidth(175f);
        ImGui.InputTextWithHint("##Filter", "Search job or set...", ref searchFilter, 64);
        ImGui.SameLine();
        ImGui.Checkbox("Warnings Only", ref showOnlyWarnedSets);
        ImGui.Separator();

        ImGui.BeginChild("GearsetRoster", new Vector2(275, 0), true);

        bool canCreate = CanModifyGearset(out _);
        ImGui.BeginDisabled(!canCreate);

        if (ImGui.Button(" + New Set") &&
            gearsetActions.TryCreateGearset(out var newIdx, out _))
        {
            selectedGearsetId = newIdx;
            RefreshData();
        }

        ImGui.EndDisabled();
        ImGui.Spacing();

        DrawGearsetList();
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("ArmoryPaperdoll", new Vector2(0, 0), false);
        var activeGearset = snapshot!.Gearsets.FirstOrDefault(g => g.Id == selectedGearsetId);
        if (activeGearset != null)
            DrawPaperdoll(activeGearset);
        else
            ImGui.TextDisabled("Select a gearset on the left.");
        ImGui.EndChild();
    }

    private unsafe void DrawGearsetList()
    {
        var module = RaptureGearsetModule.Instance();
        int equippedId = module != null ? module->CurrentGearsetIndex : -1;

        var filtered = snapshot!.Gearsets.Where(gs =>
        {
            if (roleFilter != ArmoryRoleFilter.All && lookupService.GetJobRole(gs.ClassJobId) != roleFilter)
                return false;

            if (showOnlyWarnedSets && !warnings.Warnings.Any(w => w.GearsetId == gs.Id))
                return false;

            if (!string.IsNullOrWhiteSpace(searchFilter))
            {
                var abbr = lookupService.GetJobAbbreviation(gs.ClassJobId);
                if (!gs.Name.Contains(searchFilter, StringComparison.OrdinalIgnoreCase) &&
                    !abbr.Contains(searchFilter, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        });

        if (ImGui.BeginTable("RosterTable", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY))
        {
            ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 56f);
            ImGui.TableSetupColumn("Gearset", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("iLvl", ImGuiTableColumnFlags.WidthFixed, 38f);
            ImGui.TableSetupColumn("Warn", ImGuiTableColumnFlags.WidthFixed, 32f);
            ImGui.TableHeadersRow();

            foreach (var gs in filtered)
            {
                int warnCount = warnings.Warnings.Count(w => w.GearsetId == gs.Id);
                bool selected = gs.Id == selectedGearsetId;
                bool isEquipped = gs.Id == equippedId;

                ImGui.TableNextRow();
                if (isEquipped && !selected)
                {
                    var equippedBg = ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonHovered];
                    equippedBg.W *= 0.35f; // Brighter theme-matched tint than Header
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(equippedBg));
                }

                ImGui.TableNextColumn();
                lookupService.DrawIcon(lookupService.GetJobIconId(gs.ClassJobId), new Vector2(20, 20));
                ImGui.SameLine(0, 4);
                if (isEquipped)
                    ImGui.TextColored(ImGui.GetStyle().Colors[(int)ImGuiCol.CheckMark], lookupService.GetJobAbbreviation(gs.ClassJobId));
                else
                    ImGui.Text(lookupService.GetJobAbbreviation(gs.ClassJobId));

                ImGui.TableNextColumn();
                string displayName = isEquipped ? $"{gs.Name} [E]" : gs.Name;
                if (isEquipped)
                    ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.CheckMark]);

                if (ImGui.Selectable($"{displayName}##gs{gs.Id}", selected, ImGuiSelectableFlags.SpanAllColumns))
                    selectedGearsetId = gs.Id;

                if (isEquipped)
                    ImGui.PopStyleColor();


                ImGui.TableNextColumn();
                ImGui.Text($"{gs.ItemLevel}");

                ImGui.TableNextColumn();
                if (warnCount > 0)
                    ImGui.TextColored(new Vector4(1f, 0.45f, 0.45f, 1f), $"{warnCount}");
                else
                    ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.5f, 1f), "OK");
            }

            ImGui.EndTable();
        }
    }

    private Dictionary<byte, InventoryItemModel> GetGearsetUpgrades(GearsetModel gearset, IEnumerable<GearsetEquipmentStatusModel> comparison)
    {
        if (snapshot is null)
            return new();

        if (!upgradeCache.TryGetValue(gearset.Id, out var recommendations))
        {
            recommendations = upgradeService.FindGearsetUpgrades(
                gearset, snapshot, comparison);

            upgradeCache[gearset.Id] = recommendations;
        }

        return recommendations;
    }

    private void DrawPaperdoll(GearsetModel gearset)
    {
        var comparison = comparisonService.CompareGearset(gearset, snapshot!).ToDictionary(c => c.SlotIndex);
        var upgrades = GetGearsetUpgrades(gearset, comparison.Values);
        var itemsBySlot = gearset.Items.ToDictionary(i => i.SlotIndex);
        var gsWarnings = warnings.Warnings.Where(w => w.GearsetId == gearset.Id).ToList();

        float availWidth = ImGui.GetContentRegionAvail().X;
        float sideWidth = Math.Clamp((availWidth - 210f) * 0.5f, 200f, 340f);
        float centerWidth = Math.Max(200f, availWidth - (sideWidth * 2f) - 16f);

        ImGui.BeginChild("LeftArmorCol", new Vector2(sideWidth, 0), false);
        ImGui.TextDisabled("ARMOR");
        ImGui.Separator();
        foreach (int slotIdx in LeftArmorSlots)
        {
            itemsBySlot.TryGetValue((byte)slotIdx, out var item);
            comparison.TryGetValue((byte)slotIdx, out var status);
            upgrades.TryGetValue((byte)slotIdx, out var upgrade);
            DrawSlotCard(slotIdx, item, status, sideWidth, upgrade);
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("CenterHubCol", new Vector2(centerWidth, 0), true);
        ImGui.SetCursorPosX(Math.Max(8f, (centerWidth - 52f) * 0.5f));
        lookupService.DrawIcon(lookupService.GetJobIconId(gearset.ClassJobId), new Vector2(52, 52));

        CenterText(lookupService.GetJobName(gearset.ClassJobId));
        CenterText($"#{gearset.Id + 1} — {gearset.Name}");
        CenterTextColored(new Vector4(0.45f, 0.85f, 1f, 1f), $"Average iLvl {gearset.ItemLevel}");
        ImGui.Separator();
        ImGui.Spacing();

        // Checks for Unsaved Changes inside Gearset and lets you know inside Armory of GearWarden.
        bool hasUnsavedChanges = false;
        foreach (var gsItem in gearset.Items)
        {
            if (gsItem.ItemId == 0 || gsItem.SlotIndex == 13)
                continue;

            if (!comparison.TryGetValue(gsItem.SlotIndex, out var status) ||
                status.SourceContainerType == null ||
                !status.SourceInventorySlot.HasValue)
                continue;

            var physicalItem = snapshot!.EquippedItems
                .Concat(snapshot.Inventory.Items)
                .FirstOrDefault(i =>
                      i.ContainerType == status.SourceContainerType.Value &&
                      i.InventorySlot == status.SourceInventorySlot.Value);

            if (physicalItem == null)
                continue;

            bool glamourChanged = gsItem.GlamourId != physicalItem.GlamourId;
            bool materiaChanged = !gsItem.MateriaIds.SequenceEqual(physicalItem.MateriaIds);

            if (glamourChanged || materiaChanged)
            {
                hasUnsavedChanges = true;
                break;
            }
        }

        if (hasUnsavedChanges)
        {
            ImGui.TextColored(new Vector4(1f, 0.75f, 0.25f, 1f),
                "Unsaved dye, meld, or glamour changes detected.");
            ImGui.Spacing();
        }

        DrawGearsetActionButtons(gearset, centerWidth - 16f);
        ImGui.Spacing();

        bool usesSoulCrystal = gearset.ClassJobId is not (
            1 or 2 or 3 or 4 or 5 or 6 or 7 or
            8 or 9 or 10 or 11 or 12 or 13 or 14
            or 15 or 16 or 17 or 18 or 26 or 29 or 36);

        if (usesSoulCrystal)
        {
            ImGui.TextDisabled("SOUL CRYSTAL");
            itemsBySlot.TryGetValue(13, out var soulCrystal);
            comparison.TryGetValue(13, out var soulStatus);
            DrawSlotCard(13, soulCrystal, soulStatus, centerWidth - 16f);
            ImGui.Spacing();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (gsWarnings.Count == 0)
        {
            ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.55f, 1f), "All Checks Passed");
        }
        else
        {
            ImGui.TextColored(new Vector4(1f, 0.45f, 0.45f, 1f), $"Warnings ({gsWarnings.Count}):");
            foreach (var w in gsWarnings)
            {
                ImGui.Bullet();
                ImGui.SameLine();
                ImGui.TextWrapped(w.Message);
            }
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("RightAccCol", new Vector2(0, 0), false);
        ImGui.TextDisabled("WEAPONS & ACCESSORIES");
        ImGui.Separator();
        foreach (int slotIdx in RightAccessorySlots)
        {
            itemsBySlot.TryGetValue((byte)slotIdx, out var item);
            comparison.TryGetValue((byte)slotIdx, out var status);
            upgrades.TryGetValue((byte)slotIdx, out var upgrade);
            DrawSlotCard(slotIdx, item, status, sideWidth, upgrade);
        }
        ImGui.EndChild();
    }

    private void DrawSlotCard(int slotIndex, GearsetItemModel? item, GearsetEquipmentStatusModel? status, float width, InventoryItemModel? upgrade = null)
    {
        var slotName = slotIndex < SlotNames.Length ? SlotNames[slotIndex] : $"Slot {slotIndex}";
        bool hasItem = item != null && item.ItemId != 0;
        bool isMissing = hasItem && (item!.IsMissing || status?.Availability == GearsetItemAvailability.Missing);

        InventoryItemModel? invItem = null;
        if (hasItem && status?.SourceContainerType != null && status.SourceInventorySlot.HasValue)
        {
            invItem = snapshot!.EquippedItems
                .Concat(snapshot.Inventory.Items)
                .FirstOrDefault(i =>
                    i.ContainerType == status.SourceContainerType.Value &&
                    i.InventorySlot == status.SourceInventorySlot.Value);
        }

        float condPct = invItem != null ? durabilityService.GetDurabilityPercentage(invItem) : 100f;
        bool lowCond = invItem != null && condPct < configuration.LowDurabilityWarningThreshold;

        var borderColor = isMissing
            ? new Vector4(0.95f, 0.3f, 0.3f, 0.95f)
            : lowCond
                ? new Vector4(1f, 0.7f, 0.25f, 0.9f)
                : hasItem
                    ? new Vector4(0.28f, 0.46f, 0.66f, 0.75f)
                    : new Vector4(0.35f, 0.35f, 0.35f, 0.45f);

        ImGui.PushStyleColor(ImGuiCol.Border, borderColor);
        ImGui.BeginChild($"SlotCard_{slotIndex}", new Vector2(width - 6f, 70f), true, ImGuiWindowFlags.NoScrollbar);
        ImGui.PopStyleColor();

        if (hasItem)
        {
            lookupService.DrawIcon(
                lookupService.GetItemIconId(item!.ItemId),
                new Vector2(50, 50));
        }
        else
        {
            ImGui.Dummy(new Vector2(50, 50));
        }

        ImGui.SameLine();
        ImGui.BeginGroup();

        uint ilvl = hasItem ? lookupService.GetItemLevel(item!.ItemId) : 0;
        var slotHeader = ilvl > 0
            ? $"{slotName.ToUpperInvariant()}  •  i{ilvl}"
            : slotName.ToUpperInvariant();

        if (upgrade != null)
        {
            var upgradeLabel = "▲ Upgrade";
            float availableWidth = ImGui.GetContentRegionAvail().X;

            if (ImGui.CalcTextSize(slotHeader).X + 6f +
                ImGui.CalcTextSize(upgradeLabel).X > availableWidth)
            {
                upgradeLabel = "▲";
            }

            ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.55f, 1f), upgradeLabel);

            ImGui.SameLine(0, 6);
        }

        ImGui.TextDisabled(slotHeader);

        if (hasItem)
        {
            ImGui.Text(lookupService.GetItemName(item!.ItemId));

            if (isMissing)
            {
                ImGui.TextColored(new Vector4(1f, 0.35f, 0.35f, 1f), "MISSING FROM BAGS");
            }
            else if (slotIndex != 13)
            {
                var condCol = lowCond ? new Vector4(1f, 0.4f, 0.35f, 1f) : new Vector4(0.65f, 0.88f, 0.65f, 1f);
                ImGui.TextColored(condCol, $"{condPct:F0}%");

                if (item!.MateriaSlotCount > 0)
                {
                    ImGui.SameLine();
                    DrawMateriaPips(item);
                }
            }
            else
            {
                ImGui.TextColored(new Vector4(0.55f, 0.85f, 1f, 1f), "Equipped");
            }
        }
        else
        {
            ImGui.TextDisabled("Empty");
        }

        ImGui.EndGroup();
        ImGui.EndChild();

        if (ImGui.IsItemHovered() && hasItem)
        {
            ImGui.BeginTooltip();
            ImGui.Text(lookupService.GetItemName(item!.ItemId));
            ImGui.TextDisabled($"Slot: {slotName} | iLvl: {ilvl}");
            if (status != null)
                ImGui.Text($"Location: {status.Availability}");

            if (invItem != null && slotIndex != 13)
                ImGui.Text($"Condition: {condPct:F1}%");

            if (item.GlamourId != 0)
                ImGui.TextColored(new Vector4(0.75f, 0.65f, 1f, 1f), $"Glamour: {lookupService.GetItemName(item.GlamourId, false)}");

            if (item.MateriaSlotCount > 0)
            {
                ImGui.Separator();
                ImGui.Text($"Materia ({item.MateriaIds.Count(id => id != 0)}/{item.MateriaSlotCount} normal slots):");
                for (int m = 0; m < item.MateriaIds.Length; m++)
                {
                    if (item.MateriaIds[m] == 0) continue;
                    ImGui.BulletText(lookupService.GetMateriaName(item.MateriaIds[m], item.MateriaGrades[m]));
                }
            }

            if (upgrade != null)
            {
                uint upgradeLevel = lookupService.GetItemLevel(upgrade.ItemId);

                ImGui.Separator();

                ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.55f, 1f),
                    "Potential Upgrade");

                lookupService.DrawIcon(lookupService.GetItemIconId(upgrade.ItemId),
                    new Vector2(28, 28));

                ImGui.SameLine();
                ImGui.Text(lookupService.GetItemName(upgrade.ItemId));

                ImGui.Text($"Item Level: {ilvl} → {upgradeLevel} (+{upgradeLevel - ilvl})");

                var location = upgrade.ContainerType.ToString()
                    .StartsWith("Armory", StringComparison.Ordinal)
                    ? "Armoury Chest"
                    : "Inventory";

                ImGui.TextDisabled($"Location: {location}");
            }

            ImGui.EndTooltip();
        }
    }

    private static void DrawMateriaPips(GearsetItemModel item)
    {
        int meldedCount = item.MateriaIds.Count(id => id != 0);
        int totalPips = Math.Max((int)item.MateriaSlotCount, meldedCount);

        for (int i = 0; i < totalPips; i++)
        {
            if (i > 0) ImGui.SameLine(0, 2);
            bool filled = i < meldedCount;
            bool overmeld = i >= item.MateriaSlotCount;

            var color = !filled
                ? new Vector4(0.45f, 0.45f, 0.45f, 0.8f)
                : overmeld
                    ? new Vector4(0.95f, 0.4f, 0.35f, 1f)
                    : new Vector4(0.35f, 0.85f, 0.95f, 1f);

            ImGui.TextColored(color, filled ? "●" : "○");
        }
    }

    private void DrawOverviewView()
    {
        ImGui.Text("Armory Overview");
        ImGui.Separator();

        var equipmentItems = snapshot!.Inventory.Items
            .Concat(snapshot.EquippedItems)
            .Where(i => i.IsEquipment)
            .ToList();

        var broken = durabilityService.GetBrokenItems(equipmentItems);
        var lowDur = durabilityService.GetItemsBelowWarningThreshold(equipmentItems, configuration.LowDurabilityWarningThreshold);

        ImGui.Text($"Saved Gearsets: {snapshot.Gearsets.Count}");
        ImGui.Text($"Armoury Chest Items: {snapshot.ArmoryItemCount}");
        ImGui.Text($"Equipped Items: {snapshot.EquippedItems.Count}");
        ImGui.Text($"Broken Items: {broken.Count}");
        ImGui.Text($"Low Durability Items: {lowDur.Count}");
        ImGui.Text($"Total Active Warnings: {warnings.TotalWarnings}");
    }

    private void DrawWarningsView()
    {
        ImGui.Text($"Warnings ({warnings.TotalWarnings})");
        ImGui.Separator();

        if (warnings.Warnings.Count == 0)
        {
            ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.55f, 1f), "No warnings found.");
            return;
        }

        foreach (var w in warnings.Warnings)
        {
            ImGui.BulletText($"[{w.Severity}] {w.Title}: {w.Message}");
        }
    }

    private void DrawSharedGearView()
    {
        ImGui.Text($"Shared Gear ({sharedGear.Count} items)");
        ImGui.Separator();

        foreach (var sg in sharedGear)
        {
            var sets = string.Join(", ", sg.Requirements.Select(r =>
                $"{r.GearsetName} ({lookupService.GetJobAbbreviation(r.ClassJobId)})"));
            ImGui.BulletText($"{lookupService.GetItemName(sg.ItemId)} — {sg.AvailableCount}/{sg.RequiredCount} copies ({sets})");
        }
    }

    private void DrawSettingsView()
    {
        ImGui.Text("Settings");
        ImGui.Separator();

        bool changed = false;

        ImGui.Text("Appearance");

        var selectedTheme = (int)configuration.InterfaceTheme;

        string[] themeOptions =
            [
            "Follow Dalamud",
            "GearWarden Dark"
            ];

        if (ImGui.Combo("Interface Theme", ref selectedTheme, themeOptions, themeOptions.Length))
        {
            configuration.InterfaceTheme = (GearWardenTheme)selectedTheme;
            configuration.Save();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var wb = configuration.WarnAboutBrokenEquipment;
        if (ImGui.Checkbox("Warn about broken equipment", ref wb)) { configuration.WarnAboutBrokenEquipment = wb; changed = true; }

        var wl = configuration.WarnAboutLowDurability;
        if (ImGui.Checkbox("Warn about low durability", ref wl)) { configuration.WarnAboutLowDurability = wl; changed = true; }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.Text("Pop-Up Alerts & Native Intergration");

        var enabledPopups = configuration.EnableWarningPopups;
        if (ImGui.Checkbox("Enable automatic pop-up alerts on login & gearset change", ref enabledPopups))
        {
            configuration.EnableWarningPopups = enabledPopups;
            changed = true;
        }

        if (configuration.EnableWarningPopups)
        {
            ImGui.Indent();
            var equippedOnly = configuration.PopupEquippedGearsetOnly;
            if (ImGui.Checkbox("Only pop up alerts for my currently equipped gearset", ref equippedOnly))
            {
                configuration.PopupEquippedGearsetOnly = equippedOnly;
                changed = true;
            }
            ImGui.Unindent();
        }

        var replaceNative = configuration.ReplaceNativeGearsetWindow;
        if (ImGui.Checkbox("Open GearWarden instead of FFXIV's native Gear Set List", ref replaceNative))
        {
            configuration.ReplaceNativeGearsetWindow = replaceNative;
            changed = true;
        }

        var nativeTooltips = configuration.EnableNativeUpgradeTooltips;

        if (ImGui.Checkbox("Show upgrades alongside native item tooltips",
            ref nativeTooltips))
        {
            configuration.EnableNativeUpgradeTooltips = nativeTooltips;
            configuration.Save();
        }

        if (configuration.WarnAboutLowDurability)
        {
            var threshold = configuration.LowDurabilityWarningThreshold;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.SliderFloat("Low Durability Threshold", ref threshold, 5f, 95f, "%.0f%%"))
            {
                configuration.LowDurabilityWarningThreshold = threshold;
                changed = true;
            }
        }

        var wm = configuration.WarnAboutMissingEquipment;
        if (ImGui.Checkbox("Warn about missing equipment", ref wm)) { configuration.WarnAboutMissingEquipment = wm; changed = true; }

        var wmat = configuration.WarnAboutMissingMateria;
        if (ImGui.Checkbox("Warn about missing materia", ref wmat)) { configuration.WarnAboutMissingMateria = wmat; changed = true; }

        var wil = configuration.WarnAboutLowItemLevel;
        if (ImGui.Checkbox("Warn about low item level", ref wil)) { configuration.WarnAboutLowItemLevel = wil; changed = true; }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Text("Per-Gearset Rules");

        if (snapshot is not null && ImGui.BeginTable("PerSetRules", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY))

        {

            ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 60f);
            ImGui.TableSetupColumn("Gearset", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Check Materia", ImGuiTableColumnFlags.WidthFixed, 95f);
            ImGui.TableSetupColumn("Target iLvl", ImGuiTableColumnFlags.WidthFixed, 105f);
            ImGui.TableHeadersRow();

            foreach (var gs in snapshot!.Gearsets)
            {
                ImGui.TableNextRow();

                // Column 1: Job
                ImGui.TableNextColumn();
                ImGui.Text(lookupService.GetJobAbbreviation(gs.ClassJobId));

                // Column 2: Gearset Name & Current iLvl
                ImGui.TableNextColumn();
                ImGui.Text($"{gs.Name} (i{gs.ItemLevel})");

                // Column 3: Check Materia
                ImGui.TableNextColumn();
                bool trackMat = configuration.MissingMateriaWarningGearsets.Contains(gs.Id);
                if (ImGui.Checkbox($"##mat_{gs.Id}", ref trackMat))
                {
                    if (trackMat)
                        configuration.MissingMateriaWarningGearsets.Add(gs.Id);
                    else
                        configuration.MissingMateriaWarningGearsets.Remove(gs.Id);
                    changed = true;
                }

                // Column 4: (Placholder for Piece 4)
                ImGui.TableNextColumn();
                configuration.GearsetTargetItemLevels.TryGetValue(gs.Id, out short savedTarget);
                int targetIlvl = savedTarget;
                ImGui.SetNextItemWidth(90f);
                if (ImGui.InputInt($"##ilvl_{gs.Id}", ref targetIlvl, 5, 10))
                {
                    configuration.GearsetTargetItemLevels[gs.Id] = (short)Math.Clamp(targetIlvl, 0, short.MaxValue);
                    changed = true;
                }
            }

            ImGui.EndTable();
        }

        if (changed)
        {
            configuration.Save();
            RefreshData();
        }
    }

    private static void CenterText(string text)
    {
        float textWidth = ImGui.CalcTextSize(text).X;
        ImGui.SetCursorPosX(Math.Max(8f, (ImGui.GetWindowWidth() - textWidth) * 0.5f));
        ImGui.Text(text);
    }

    private static void CenterTextColored(Vector4 color, string text)
    {
        float textWidth = ImGui.CalcTextSize(text).X;
        ImGui.SetCursorPosX(Math.Max(8f, (ImGui.GetWindowWidth() - textWidth) * 0.5f));
        ImGui.TextColored(color, text);
    }

    private void DrawUnusedArmoryView()
    {
        // 1. Collect every ItemId used across all saved gearsets.
        var usedItemIds = snapshot!.Gearsets
            .SelectMany(gs => gs.Items)
            .Where(gsitem => gsitem.ItemId != 0)
            .Select(gsitem => gsitem.ItemId)
            .ToHashSet();

        // 2. Find Armoury Chest items that are NOT in any gearset.
        var unusedItems = snapshot.Inventory.Items
            .Where(invItem => invItem.ContainerType.ToString().StartsWith("Armory"))
            .Where(invItem => invItem.ItemId != 0 && !usedItemIds.Contains(invItem.ItemId))
            .OrderBy(invItem => lookupService.GetItemLevel(invItem.ItemId))
            .ToList();

        ImGui.Text($"Unused Armoury Chest Items ({unusedItems.Count})");
        ImGui.TextDisabled("Equipment sitting in your Armoury Chest that is not saved to any gearset.");
        ImGui.SetNextItemWidth(220f);
        ImGui.InputTextWithHint("##UnusedFilter", "Filter item or tab (e.g. Body)....", ref unusedSearchFilter, 64);
        ImGui.Separator();

        if (unusedItems.Count == 0)
        {
            ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.55f, 1f), "Every Item in your Armoury Chest is assigned to a gearset!");
            return;
        }

        if (ImGui.BeginTable("UnusedArmouryTable", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY))
        {
            ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Armoury Tab", ImGuiTableColumnFlags.WidthFixed, 150f);
            ImGui.TableSetupColumn("iLvl", ImGuiTableColumnFlags.WidthFixed, 50f);
            ImGui.TableSetupColumn("Condition", ImGuiTableColumnFlags.WidthFixed, 75f);
            ImGui.TableHeadersRow();

            foreach (var invItem in unusedItems)
            {
                var itemName = lookupService.GetItemName(invItem.ItemId);
                var tabName = invItem.ContainerType.ToString().Replace("Armory", "");
                if (!string.IsNullOrWhiteSpace(unusedSearchFilter) &&
                    !itemName.Contains(unusedSearchFilter, StringComparison.OrdinalIgnoreCase) &&
                    !tabName.Contains(unusedSearchFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                lookupService.DrawIcon(lookupService.GetItemIconId(invItem.ItemId), new Vector2(20, 20));
                ImGui.SameLine(0, 6);
                ImGui.Text(lookupService.GetItemName(invItem.ItemId));

                ImGui.TableNextColumn();
                ImGui.TextDisabled(invItem.ContainerType.ToString().Replace("Armory", ""));

                ImGui.TableNextColumn();
                ImGui.Text($"{lookupService.GetItemLevel(invItem.ItemId)}");

                ImGui.TableNextColumn();
                ImGui.Text($"{durabilityService.GetDurabilityPercentage(invItem):F0}%");
            }

            ImGui.EndTable();
        }
    }

    private bool CanModifyGearset(out string blockedReason)
    {
        return gearsetActions.CanModifyGearset(out blockedReason);
    }

    private unsafe void DrawGearsetActionButtons(GearsetModel gearset, float buttonWidth)
    {
        var module = RaptureGearsetModule.Instance();
        if (module == null)
            return;

        bool canModify = CanModifyGearset(out var blockedReason);

        ImGui.BeginDisabled(!canModify);

        if (ImGui.Button("Equip Gearset", new Vector2(buttonWidth, 28)))
        {
            gearsetActions.TryRequestEquipGearset(gearset.Id, out _);
            RefreshData();
        }

        if (module->CurrentGearsetIndex == gearset.Id)
        {
            if (ImGui.Button("Update Gearset", new Vector2(buttonWidth, 26)))
            {
                gearsetActions.TryUpdateGearset(gearset.Id, out _);
                RefreshData();
            }
        }

        ImGui.Spacing();

        float halfWidth = (buttonWidth - 6f) * 0.5f;

        // Move Up / Down Reordering
        ImGui.BeginDisabled(!snapshot!.Gearsets.Any(gs => gs.Id < gearset.Id));
        if (ImGui.Button("Move Up", new Vector2(halfWidth, 24)))
        {
            if (gearsetActions.TryMoveGearset(gearset.Id, -1, out var newId, out var reason))
            {
                selectedGearsetId = newId;
                gearsetActionError = string.Empty;
            }
            else
            {
                gearsetActionError = reason;
            }

            pendingDeleteGearset = null;
            RefreshData();
        }
        ImGui.EndDisabled();

        ImGui.SameLine(0, 6);

        ImGui.BeginDisabled(!snapshot!.Gearsets.Any(gs => gs.Id > gearset.Id));
        if (ImGui.Button("Move Down", new Vector2(halfWidth, 24)))
        {
            if (gearsetActions.TryMoveGearset(gearset.Id, 1, out var newId, out var reason))
            {
                selectedGearsetId = newId;
                gearsetActionError = string.Empty;
            }
            else
            {
                gearsetActionError = reason;
            }

            pendingDeleteGearset = null;
            RefreshData();
        }
        ImGui.EndDisabled();

        ImGui.Spacing();

        // Two-Click Safe Delete Button
        // Two-click safe deletion
        bool isEquipped = module->CurrentGearsetIndex == gearset.Id;

        if (pendingDeleteGearset?.Id != gearset.Id ||
            !canModify || isEquipped)
        {
            pendingDeleteGearset = null;
        }

        ImGui.BeginDisabled(isEquipped);

        if (pendingDeleteGearset is { } pending)
        {
            ImGui.PushStyleColor(ImGuiCol.Button,
                new Vector4(0.75f, 0.2f, 0.2f, 1f));

            if (ImGui.Button("Confirm Delete?", new Vector2(halfWidth, 26)))
            {
                pendingDeleteGearset = null;

                if (gearsetActions.TryDeleteGearset(
                    pending, out var reason))
                {
                    selectedGearsetId = -1;
                    gearsetActionError = string.Empty;
                }
                else
                {
                    gearsetActionError = reason;
                }

                RefreshData();
            }

            ImGui.PopStyleColor();

            ImGui.SameLine(0, 6);

            if (ImGui.Button("Cancel", new Vector2(halfWidth, 26)))
                pendingDeleteGearset = null;
        }
        else
        {
            if (ImGui.Button("Delete Gearset", new Vector2(buttonWidth, 26)))
                pendingDeleteGearset = gearset;
        }

        ImGui.EndDisabled();

        if (!canModify)
        {
            ImGui.TextColored(new Vector4(1f, 0.65f, 0.25f, 1f), blockedReason);
        }

        if (!string.IsNullOrEmpty(gearsetActionError))
            ImGui.TextWrapped(gearsetActionError);
    }

}
