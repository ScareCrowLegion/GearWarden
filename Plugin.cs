using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Gui;
using Dalamud.Interface.Windowing;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using GearWarden.Services;
using GearWarden.Windows;
using GearWarden.Models;
using System;
using System.Numerics;
using System.Collections.Generic;

namespace GearWarden;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static IGameGui GameGui { get; private set; } = null!;

    [PluginService]
    internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;

    [PluginService]
    internal static INotificationManager NotificationManager { get; private set; } = null!;

    [PluginService]
    internal static ICondition Condition {  get; private set; } = null!;

    [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService]
    internal static IPluginLog Log { get; private set; } = null!;

    [PluginService]
    internal static IGameInventory GameInventory { get; private set; } = null!;

    [PluginService]
    internal static IClientState ClientState { get; private set;  } = null!;

    [PluginService]
    internal static IPlayerState PlayerState { get; private set; } = null!;

    [PluginService]
    internal static IFramework Framework {  get; private set; } = null!;

    [PluginService]
    internal static ITextureProvider TextureProvider { get; private set; } = null!;

    [PluginService]
    internal static IDataManager DataManager { get; private set; } = null!;

    private const string CommandName = "/gearwarden";

    public Configuration Configuration { get; private set; } = null!;
    public GearsetReaderService GearsetReader { get; }
    public InventoryReaderService InventoryReader { get; }
    public GearWardenDataService DataService { get; }
    public GearWardenWarningService WarningService { get; }
    public SharedGearService SharedGearService { get; }
    public readonly WindowSystem WindowSystem = new("GearWarden");
    private MainWindow MainWindow { get; init; }
    private GearsetQuickWindow QuickWindow { get; init; }
    private NativeTooltipCompanionWindow TooltipCompanion { get; init; }
    private WarningPopupWindow WarningPopup { get; init; }
    private GearsetActionService GearsetActions { get; }
    private NativeTooltipUpgradeService TooltipUpgradeService { get; }
    private DateTime? nextBackgroundCheckUtc;
    private DateTime nextTooltipSnapshotRefreshUtc;
    private int lastSeenGearsetIndex = -2;
    private int? lastSavedGearsetFingerprint;
    private DateTime? nextSavedGearsetCheckUtc;
    internal static bool AllowNativeGearsetListOnce { get; set; } = false;

    private unsafe void ObserveNativeItemTooltip()
    {
        if (!Configuration.EnableNativeUpgradeTooltips ||
            !ClientState.IsLoggedIn || GameGui.GameUiHidden)
        {
            TooltipCompanion.HideTooltip();
            return;
        }

        var addon = (AtkUnitBase*)GameGui
            .GetAddonByName("ItemDetail", 1).Address;

        ulong itemId = GameGui.HoveredItem;

        if (addon == null ||
            !addon->IsVisible ||
            addon->RootNode == null ||
            itemId == 0 ||
            itemId > uint.MaxValue)
        {
            TooltipCompanion.HideTooltip();
            return;
        }

        float width = addon->GetScaledWidth(true);
        float height = addon->GetScaledHeight(true);

        if (!float.IsFinite(width) ||
            !float.IsFinite(height) ||
            width <= 0 || height <= 0)
        {
            TooltipCompanion.HideTooltip();
            return;
        }

        if (!TooltipUpgradeService.HasSnapshot)
        {
            if (DateTime.UtcNow < nextTooltipSnapshotRefreshUtc)
            {
                TooltipCompanion.HideTooltip();
                return;
            }

            TooltipUpgradeService.UpdateSnapshot(
                DataService.CaptureSnapshot());

            nextTooltipSnapshotRefreshUtc =
                DateTime.UtcNow.AddMilliseconds(500);
        }

        var upgrades = TooltipUpgradeService.GetUpgrades((uint)itemId);

        if (upgrades.Count == 0)
        {
            TooltipCompanion.HideTooltip();
            return;
        }

        TooltipCompanion.ShowTooltip(
            (uint)itemId,
            upgrades,
            new Vector2(addon->X, addon->Y),
            new Vector2(width, height));
    }

    private void OnArmoryDataRefreshed(GearWardenDataSnapshot snapshot, GearWardenWarningCollection warnings)
    {
        if (Configuration.EnableNativeUpgradeTooltips)
            TooltipUpgradeService.UpdateSnapshot(snapshot);
    }

    public void DrawWindows()
    {
        ObserveNativeItemTooltip();
        using var themeScope =
            GearWardenThemeService.Apply(Configuration.InterfaceTheme);

        WindowSystem.Draw();
    }

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Configuration.Save();

        GearsetReader = new GearsetReaderService(DataManager, Log);

        InventoryReader = new InventoryReaderService(GameInventory, DataManager, Log);

        DataService = new GearWardenDataService(
            GearsetReader,
            InventoryReader);

        SharedGearService = new SharedGearService();

        WarningService = new GearWardenWarningService(
            new EquipmentDurabilityService(),
            new GearsetComparisonService());

        var lookupService = new GameLookupService(DataManager, TextureProvider, PlayerState);

        var upgradeService = new EquipmentUpgradeService(lookupService);

        TooltipUpgradeService = new NativeTooltipUpgradeService(lookupService, upgradeService);

        TooltipCompanion = new NativeTooltipCompanionWindow(lookupService);

        GearsetActions = new GearsetActionService(Condition, ClientState, GearsetReader, Configuration);

        GearsetActions.GearsetActionRequested += ScheduleBackgroundCheck;

        WarningPopup = new WarningPopupWindow(lookupService, gearsetId => MainWindow!.InspectGearsetFromAlert(gearsetId));

        MainWindow = new MainWindow(DataService, WarningService, SharedGearService, lookupService, upgradeService, GearsetActions, WarningPopup, Configuration);

        QuickWindow = new GearsetQuickWindow(GearsetReader, lookupService, DataService, WarningService, Configuration,  GearsetActions, () =>
        {
            MainWindow.IsOpen = true;
        },
        gearsetId => MainWindow.InspectGearsetFromAlert(gearsetId));

        MainWindow.DataRefreshed += QuickWindow.ApplySnapshot;

        MainWindow.DataRefreshed += OnArmoryDataRefreshed;

        WindowSystem.AddWindow(MainWindow);
        WindowSystem.AddWindow(WarningPopup);
        WindowSystem.AddWindow(QuickWindow);
        WindowSystem.AddWindow(TooltipCompanion);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the GearWarden equipment monitoring window."
        });

        PluginInterface.UiBuilder.Draw += DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        ClientState.Login += ScheduleBackgroundCheck;
        ClientState.ClassJobChanged += OnClassJobChanged;
        Framework.Update += OnFrameworkUpdate;
        GameInventory.InventoryChanged += OnInventoryChanged;
        GameGui.AgentUpdate += OnAgentUpdate;

        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "GearSetList", OnGearsetListSetup);

        if (ClientState.IsLoggedIn)
            ScheduleBackgroundCheck();

        Log.Information("GearWarden initialized successfully.");
    }

    private void OnInventoryChanged(IReadOnlyCollection<InventoryEventArgs> args)
    {
        TooltipUpgradeService.InvalidateSnapshot();
    }

    private void CheckSavedGearsetChanges()
    {
        if (nextSavedGearsetCheckUtc.HasValue &&
            DateTime.UtcNow < nextSavedGearsetCheckUtc.Value)
            return;

        if (lastSavedGearsetFingerprint.HasValue &&
            !nextSavedGearsetCheckUtc.HasValue)
            return;

        var fingerprint = GearsetReader.GetSavedGearsetFingerprint();

        if (!fingerprint.HasValue)
        {
            nextSavedGearsetCheckUtc =
                DateTime.UtcNow.AddMilliseconds(500);

            return;
        }

        nextSavedGearsetCheckUtc = null;

        bool changed = lastSavedGearsetFingerprint.HasValue &&
            lastSavedGearsetFingerprint.Value != fingerprint.Value;

        lastSavedGearsetFingerprint = fingerprint;

        if (!changed)
            return;

        TooltipUpgradeService.InvalidateSnapshot();
    }

    private void OnAgentUpdate(AgentUpdateFlag flags)
    {
        if ((flags & AgentUpdateFlag.ActionBarUpdate) ==
            AgentUpdateFlag.None)
            return;

        nextSavedGearsetCheckUtc ??=
        DateTime.UtcNow.AddMilliseconds(500);
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        ClientState.Login -= ScheduleBackgroundCheck;
        ClientState.ClassJobChanged -= OnClassJobChanged;
        Framework.Update -= OnFrameworkUpdate;
        GameInventory.InventoryChanged -= OnInventoryChanged;
        GameGui.AgentUpdate -= OnAgentUpdate;

        AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "GearSetList", OnGearsetListSetup);

        MainWindow.DataRefreshed -= QuickWindow.ApplySnapshot;
        MainWindow.DataRefreshed -= OnArmoryDataRefreshed;

        GearsetActions.GearsetActionRequested -= ScheduleBackgroundCheck;

        WindowSystem.RemoveAllWindows();

        CommandManager.RemoveHandler(CommandName);
    }

    private void OnCommand(string command, string args)
    {
        if (string.Equals(args.Trim(), "quick",
            StringComparison.OrdinalIgnoreCase))
        {
            QuickWindow.ToggleStandalone();
            return;
        }

        ToggleMainUi();
    }

    public void ToggleMainUi()
    {
        MainWindow.Toggle();
    }

    private void ScheduleBackgroundCheck()

    {
        TooltipUpgradeService.InvalidateSnapshot();
        nextBackgroundCheckUtc = DateTime.UtcNow.AddSeconds(3);
    }

    private void OnClassJobChanged(uint classJobId)
    {
        ScheduleBackgroundCheck();
    }

    private unsafe void OnFrameworkUpdate(IFramework framework)
    {
        if (!ClientState.IsLoggedIn)
        {
            lastSeenGearsetIndex = -2;
            lastSavedGearsetFingerprint = null;
            nextSavedGearsetCheckUtc = null;
            if (TooltipUpgradeService.HasSnapshot)
                TooltipUpgradeService.InvalidateSnapshot();
            return;
        }

        CheckSavedGearsetChanges();

        var module = RaptureGearsetModule.Instance();
        int currentGs = module != null ? module->CurrentGearsetIndex : -1;

        // Trigger a 2-second delayed check whenever login or gearset swap occurs
        if (currentGs != lastSeenGearsetIndex)
        {
            TooltipUpgradeService.InvalidateSnapshot();
            lastSeenGearsetIndex = currentGs;
            nextBackgroundCheckUtc = DateTime.UtcNow.AddSeconds(2);
        }

        if (nextBackgroundCheckUtc is not null &&
            DateTime.UtcNow >= nextBackgroundCheckUtc.Value)
        {
            if (!IsSafeToShowPopup())
                return;

            nextBackgroundCheckUtc = null;
            MainWindow.CheckForWarnings(forceNotify: true);
        }
    }

    private bool IsSafeToShowPopup()
    {
        if (Condition[ConditionFlag.InCombat])
            return false;

        if (Condition[ConditionFlag.BoundByDuty] ||
            Condition[ConditionFlag.BoundByDuty56] ||
            Condition[ConditionFlag.BoundByDuty95])
            return false;

        if (Condition[ConditionFlag.OccupiedInCutSceneEvent] ||
            Condition[ConditionFlag.WatchingCutscene] ||
            Condition[ConditionFlag.WatchingCutscene78])
            return false;

        return true;
    }

    private unsafe void OnGearsetListSetup(AddonEvent type, AddonArgs args)
    {
        if (!Configuration.ReplaceNativeGearsetWindow)
            return;

        if (AllowNativeGearsetListOnce)
        {
            AllowNativeGearsetListOnce = false;
            return;
        }

        var addon = (AtkUnitBase*)args.Addon.Address;

        if (addon == null)
            return;

        addon->Close(true);

        QuickWindow.OpenFromNativeList();
    }
}
