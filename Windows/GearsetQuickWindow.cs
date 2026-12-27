using GearWarden.Models;
using GearWarden.Services;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;
using System.Numerics;
using System.Threading;

namespace GearWarden.Windows;

public sealed class GearsetQuickWindow : Window
{
    private readonly System.Action openArmory;
    private readonly System.Action<int> inspectGearsets;
    private readonly GearsetReaderService gearsetReader;
    private readonly GameLookupService lookupService;
    private readonly GearWardenDataService dataService;
    private readonly GearWardenWarningService warningService;
    private readonly GearsetActionService gearsetActions;
    private readonly Configuration configuration;
    private GearsetModel? pendingDeleteGearset;
    private bool openDeleteConfirmation;

    internal bool OpenedFromNativeList { get; private set; }

    private readonly Dictionary<byte, int> warningCounts = new();
    private static readonly Vector2 QuickWindowSize = new(420, 480);

    private List<GearsetModel> gearsets = [];
    private int selectedGearsetId = -1;
    private ArmoryRoleFilter roleFilter = ArmoryRoleFilter.All;
    private string searchFilter = string.Empty;
    private string actionError = string.Empty;

    public GearsetQuickWindow(GearsetReaderService gearsetReader, GameLookupService lookupService, GearWardenDataService dataService, GearWardenWarningService warningSerivce, Configuration configuration, GearsetActionService gearsetActions, System.Action openArmory, System.Action<int> inspectGearsets)
        : base("GearWarden - Gearset###GearWardenQuickView")
    {
        this.openArmory = openArmory;
        this.gearsetReader = gearsetReader;
        this.lookupService = lookupService;
        this.dataService = dataService;
        this.warningService = warningSerivce;
        this.configuration = configuration;
        this.gearsetActions = gearsetActions;
        this.inspectGearsets = inspectGearsets;

        Flags |= ImGuiWindowFlags.NoResize |
                 ImGuiWindowFlags.NoCollapse;

        Size = new Vector2(420, 480);
        SizeCondition = ImGuiCond.Always;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = QuickWindowSize,
            MaximumSize = QuickWindowSize
        };
    }

    internal void OpenFromNativeList()
    {
        OpenedFromNativeList = TryGetCharacterPanelBounds(out _, out _);
        IsOpen = true;
    }

    internal void ToggleStandalone()
    {
        OpenedFromNativeList = false;
        Toggle();
    }

    public override void PreOpenCheck()
    {
        UpdateCharacterAttachment();
    }

    private void UpdateCharacterAttachment()
    {
        if (!IsOpen)
            return;

        if (!OpenedFromNativeList)
        {
            Position = null;
            ForceMainWindow = false;
            Flags &= ImGuiWindowFlags.NoResize |
                     ImGuiWindowFlags.NoCollapse;
            return;
        }

        if (!TryGetCharacterPanelBounds(
            out var characterPosition, out var characterSize))
        {
            IsOpen = false;
            OpenedFromNativeList = false;
            return;
        }

        ForceMainWindow = true;

        Flags = ImGuiWindowFlags.NoResize |
                ImGuiWindowFlags.NoCollapse |
                ImGuiWindowFlags.NoMove;

        float scale = ImGuiHelpers.GlobalScale;

        Vector2 windowSize = QuickWindowSize * scale;
        Vector2 viewportSize = ImGuiHelpers.MainViewport.Size;

        float gap = 4f * scale;

        float leftX = characterPosition.X - windowSize.X - gap;

        float rightX = characterPosition.X + characterSize.X + gap;

        float x = configuration.QuickViewPinToRight
            ? rightX
            : leftX;

        if (configuration.QuickViewPinToRight &&
            rightX + windowSize.X > viewportSize.X &&
            leftX >= 0)
        {
            x = leftX;
        }
        else if (!configuration.QuickViewPinToRight &&
            leftX < 0 &&
            rightX + windowSize.X <= viewportSize.X)
        {
            x = rightX;
        }

        Position = new Vector2(
            Math.Clamp(x, 0f,
                Math.Max(0f, viewportSize.X - windowSize.X)),
            Math.Clamp(characterPosition.Y, 0f,
                Math.Max(0f, viewportSize.Y - windowSize.Y)));

        PositionCondition = ImGuiCond.Always;
    }

    public override void OnOpen()
    {
        pendingDeleteGearset = null;
        openDeleteConfirmation = false;
        RefreshGearsets();
    }

    private void RefreshGearsets()
    {
        warningCounts.Clear();

        if (!Plugin.ClientState.IsLoggedIn)
        {
            gearsets = [];
            selectedGearsetId = -1;
            return;
        }

        var snapshot = dataService.CaptureSnapshot();

        var warnings = warningService.GetAllWarnings(
            snapshot, configuration);

        ApplySnapshot(snapshot, warnings);
    }

    internal void ApplySnapshot(GearWardenDataSnapshot snapshot, GearWardenWarningCollection warnings)
    {
        warningCounts.Clear();

        gearsets = snapshot.Gearsets;

        foreach (var warning in warnings.Warnings)
        {
            if (warning.GearsetId is byte gearsetId)
            {
                warningCounts[gearsetId] =
                    warningCounts.GetValueOrDefault(gearsetId) + 1;
            }
        }

        if (!gearsets.Exists(gs => gs.Id == selectedGearsetId))
        {
            int equippedId = gearsetReader.CurrentGearsetIndex;

            selectedGearsetId = gearsets.Exists(gs => gs.Id == equippedId)
                ? equippedId
                : gearsets.Count > 0 ? gearsets[0].Id : -1;
        }
    }

    private static unsafe bool TryGetCharacterPanelBounds(out Vector2 position, out Vector2 size)
    {
        position = Vector2.Zero;
        size = Vector2.Zero;

        if (!Plugin.ClientState.IsLoggedIn)
            return false;

        var addon = (AtkUnitBase*)Plugin.GameGui
            .GetAddonByName("Character", 1).Address;

        if (addon == null || !addon->IsVisible ||
            addon->RootNode == null)
            return false;

        position = new Vector2(addon->X, addon->Y);

        size = new Vector2(
            addon->GetScaledWidth(true),
            addon->GetScaledHeight(true));

        return size.X > 0 && size.Y > 0;
    }

    private void DrawFilters()
    {
        ImGui.SetNextItemWidth(95f);

        if (ImGui.BeginCombo("##QuickRoleFilter", roleFilter.ToString()))
        {
            foreach (var role in Enum.GetValues<ArmoryRoleFilter>())
            {
                if (ImGui.Selectable(role.ToString(), roleFilter == role))
                    roleFilter = role;
            }

            ImGui.EndCombo();
        }

        ImGui.SameLine();

        ImGui.SetNextItemWidth(-1f);

        ImGui.InputTextWithHint(
            "##QuickSearch",
            "Search gearsets...",
            ref searchFilter,
            64);
    }

    private bool MatchesFilters(GearsetModel gearset)
    {
        if (roleFilter != ArmoryRoleFilter.All &&
            lookupService.GetJobRole(gearset.ClassJobId) != roleFilter)
            return false;

        if (string.IsNullOrWhiteSpace(searchFilter))
            return true;

        return gearset.Name.Contains(
            searchFilter, StringComparison.OrdinalIgnoreCase)
            || lookupService.GetJobAbbreviation(gearset.ClassJobId)
              .Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
            || lookupService.GetJobName(gearset.ClassJobId)
              .Contains(searchFilter, StringComparison.OrdinalIgnoreCase);
    }

    private void DrawGearsetList()
    {
        int equippedId = gearsetReader.CurrentGearsetIndex;

        int? requestedGearsetId = null;
        int? requestedInspectId = null;
        (int Id, int Direction)? requestedMove = null;

        if (!ImGui.BeginTable("QuickGearsetTable", 4,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY))
            return;

        ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 60f);
        ImGui.TableSetupColumn("Gearset", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("iLvl", ImGuiTableColumnFlags.WidthFixed, 45f);
        ImGui.TableSetupColumn("Warn", ImGuiTableColumnFlags.WidthFixed, 38f);

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var gearset in gearsets)
        {
            if (!MatchesFilters(gearset))
                continue;

            bool isEquipped = gearset.Id == equippedId;

            ImGui.TableNextRow();
            ImGui.TableNextColumn();

            lookupService.DrawIcon(lookupService.GetJobIconId(gearset.ClassJobId),
                new Vector2(24, 24));

            ImGui.SameLine();

            ImGui.Text(lookupService.GetJobAbbreviation(
                gearset.ClassJobId));

            ImGui.TableNextColumn();

            string name = isEquipped
                ? $"{gearset.Name} [E]"
                : gearset.Name;

            if (ImGui.Selectable(
                $"{name}##QuickGearset{gearset.Id}",
                selectedGearsetId == gearset.Id,
                ImGuiSelectableFlags.SpanAllColumns |
                ImGuiSelectableFlags.AllowDoubleClick))
            {
                selectedGearsetId = gearset.Id;

                if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                    requestedGearsetId = gearset.Id;
            }

            if (ImGui.BeginPopupContextItem(
                $"QuickGearsetContext{gearset.Id}"))
            {
                selectedGearsetId = gearset.Id;

                ImGui.BeginDisabled(!gearsetActions.CanModifyGearset(out _));

                if (ImGui.MenuItem("Equip Gearset"))
                    requestedGearsetId = gearset.Id;

                ImGui.EndDisabled();

                if (ImGui.MenuItem("Inspect in Armory"))
                    requestedInspectId = gearset.Id;

                ImGui.Separator();

                bool filtersActive =
                    roleFilter != ArmoryRoleFilter.All ||
                    !string.IsNullOrWhiteSpace(searchFilter);

                bool canReorder =
                    !filtersActive &&
                    gearsetActions.CanModifyGearset(out _);

                ImGui.BeginDisabled(!canReorder ||
                    !gearsets.Exists(gs => gs.Id < gearset.Id));

                if (ImGui.MenuItem("Move Up"))
                    requestedMove = (gearset.Id, -1);

                ImGui.EndDisabled();

                ImGui.BeginDisabled(!canReorder ||
                    !gearsets.Exists(gs => gs.Id > gearset.Id));

                if (ImGui.MenuItem("Move Down"))
                    requestedMove = (gearset.Id, 1);

                ImGui.EndDisabled();

                if (filtersActive)
                    ImGui.TextDisabled("Clear filters to reorder.");

                ImGui.Separator();

                bool canDelete = gearsetActions.CanModifyGearset(out _) &&
                    gearset.Id != equippedId;

                ImGui.BeginDisabled(!canDelete);

                if (ImGui.MenuItem("Delete Gearset"))
                {
                    pendingDeleteGearset = gearset;
                    openDeleteConfirmation = true;
                }

                ImGui.EndDisabled();
                ImGui.EndPopup();
            }

            ImGui.TableNextColumn();
            ImGui.Text($"{gearset.ItemLevel}");

            ImGui.TableNextColumn();

            int warnCount = warningCounts.GetValueOrDefault(gearset.Id);

            if (warnCount > 0)
                ImGui.TextColored(new Vector4(1f, 0.45f, 0.45f, 1f),
                    $"{warnCount}");
            else
                ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.5f, 1f),
                    "OK");
        }

        ImGui.EndTable();

        if (requestedGearsetId.HasValue)
        {
            if (gearsetActions.TryRequestEquipGearset(
                requestedGearsetId.Value, out _))
            {
                RefreshGearsets();
            }
        }

        if (requestedInspectId.HasValue)
            inspectGearsets(requestedInspectId.Value);

        if (requestedMove.HasValue)
        {
            var move = requestedMove.Value;

            if (gearsetActions.TryMoveGearset(
                move.Id, move.Direction, out var newId, out var reason))
            {
                selectedGearsetId = newId;
                actionError = string.Empty;
            }
            else
            {
                actionError = reason;
            }

            RefreshGearsets();
        }
    }

    private void DrawDeleteConfirmation()
    {
        const string popupName =
            "Delete Gearset###GearWardenQuickDelete";

        if (openDeleteConfirmation)
        {
            ImGui.OpenPopup(popupName);
            openDeleteConfirmation = false;
        }

        if (!ImGui.BeginPopupModal(
            popupName, ImGuiWindowFlags.AlwaysAutoResize))
            return;

        GearsetModel? confirmedGearset = null;

        try
        {
            if (pendingDeleteGearset is not { } pending)
            {
                ImGui.CloseCurrentPopup();
                return;
            }

            ImGui.Text($"Delete gearset \"{pending.Name}\"?");
            ImGui.TextDisabled("Your actual equipment will not be delted.");

            ImGui.Spacing();

            bool canDelete =
                gearsetActions.CanModifyGearset(out _) &&
                pending.Id != gearsetReader.CurrentGearsetIndex;

            ImGui.BeginDisabled(!canDelete);

            if (ImGui.Button("Confirm Delete"))
            {
                confirmedGearset = pending;
                pendingDeleteGearset = null;
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndDisabled();

            ImGui.SameLine();

            if (ImGui.Button("Cancel"))
            {
                pendingDeleteGearset = null;
                ImGui.CloseCurrentPopup();
            }
        }
        finally
        {
            ImGui.EndPopup();
        }

        if (confirmedGearset is not null)
        {
            if (gearsetActions.TryDeleteGearset(
                confirmedGearset, out var reason))
            {
                selectedGearsetId = -1;
                actionError = string.Empty;
            }
            else
            {
                actionError = reason;
            }

            RefreshGearsets();
        }
    }

    public override void Draw()
    {
        if (ImGui.Button("Open Armory"))
            openArmory();

        ImGui.SameLine();

        if (ImGui.Button("Refresh"))
            RefreshGearsets();

        ImGui.SameLine();

        ImGui.BeginDisabled(!gearsetActions.CanModifyGearset(out _));

        if (ImGui.Button("+ New Set"))
        {
            if (gearsetActions.TryCreateGearset(
                out var newId, out var reason))
            {
                selectedGearsetId = newId;
                roleFilter = ArmoryRoleFilter.All;
                searchFilter = string.Empty;
                actionError = string.Empty;

                RefreshGearsets();
            }
            else
            {
                actionError = reason;
            }
        }
        ImGui.EndDisabled();

        ImGui.SameLine();

        bool canUpdate =
            gearsetActions.CanModifyGearset(out _) &&
            selectedGearsetId == gearsetReader.CurrentGearsetIndex &&
            gearsets.Exists(gs => gs.Id == selectedGearsetId && MatchesFilters(gs));

        ImGui.BeginDisabled(!canUpdate);

        if (ImGui.Button("Update"))
        {
            if (gearsetActions.TryUpdateGearset(
                selectedGearsetId, out var reason))
            {
                actionError = string.Empty;
                RefreshGearsets();
            }
            else
            {
                actionError = reason;
            }
        }

        ImGui.EndDisabled();

        if (OpenedFromNativeList)
        {
            ImGui.SameLine();

            string pinLabel = configuration.QuickViewPinToRight
                ? "Pin R"
                : "Pin L";

            if (ImGui.SmallButton($"{pinLabel}##QuickPin"))
            {
                configuration.QuickViewPinToRight =
                    !configuration.QuickViewPinToRight;

                configuration.Save();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(configuration.QuickViewPinToRight
                    ? "Preferred side: Right. Click to switch.\nUses the opposite side if space is limited."
                    : "Preferred side: Left. Click to switch.\nUses the opposite side if space is limited.");
            }
        }

        if (!string.IsNullOrEmpty(actionError))
            ImGui.TextWrapped(actionError);

        ImGui.Separator();

        if (!Plugin.ClientState.IsLoggedIn)
        {
            ImGui.TextDisabled("Log in to view gearsets.");
            return;
        }

        DrawFilters();

        ImGui.Spacing();

        if (!gearsetActions.CanModifyGearset(out var blockedReason))
            ImGui.TextDisabled(blockedReason);

        DrawGearsetList();
        DrawDeleteConfirmation();
    }
}
