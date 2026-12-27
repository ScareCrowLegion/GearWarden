using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using GearWarden.Services;
using GearWarden.Windows;
using System;
using System.Runtime.CompilerServices;
using System.Net;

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
    private WarningPopupWindow WarningPopup { get; init; }
    private GearsetActionService GearsetActions { get; }
    private DateTime? nextBackgroundCheckUtc;
    private int lastSeenGearsetIndex = -2;
    internal static bool AllowNativeGearsetListOnce { get; set; } = false;

    public void DrawWindows()
    {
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

        WindowSystem.AddWindow(MainWindow);
        WindowSystem.AddWindow(WarningPopup);
        WindowSystem.AddWindow(QuickWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the GearWarden equipment monitoring window."
        });

        PluginInterface.UiBuilder.Draw += DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        ClientState.Login += ScheduleBackgroundCheck;
        ClientState.ClassJobChanged += OnClassJobChanged;
        Framework.Update += OnFrameworkUpdate;

        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "GearSetList", OnGearsetListSetup);

        if (ClientState.IsLoggedIn)
            ScheduleBackgroundCheck();

        Log.Information("GearWarden initialized successfully.");
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawWindows;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        ClientState.Login -= ScheduleBackgroundCheck;
        ClientState.ClassJobChanged -= OnClassJobChanged;
        Framework.Update -= OnFrameworkUpdate;

        AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "GearSetList", OnGearsetListSetup);

        MainWindow.DataRefreshed -= QuickWindow.ApplySnapshot;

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
            return;
        }

        var module = RaptureGearsetModule.Instance();
        int currentGs = module != null ? module->CurrentGearsetIndex : -1;

        // Trigger a 2-second delayed check whenever login or gearset swap occurs
        if (currentGs != lastSeenGearsetIndex)
        {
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
