using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using GearWarden.Services;
using GearWarden.Windows;
using System;

namespace GearWarden;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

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

    private WarningPopupWindow WarningPopup { get; init; }

    private DateTime? nextBackgroundCheckUtc;

    private int lastSeenGearsetIndex = -2;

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

        var lookupService = new GameLookupService(DataManager, TextureProvider);

        WarningPopup = new WarningPopupWindow(lookupService, gearsetId => MainWindow!.InspectGearsetFromAlert(gearsetId));

        MainWindow = new MainWindow(DataService, WarningService, SharedGearService, lookupService, Condition, WarningPopup, Configuration);

        WindowSystem.AddWindow(MainWindow);
        WindowSystem.AddWindow(WarningPopup);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the GearWarden equipment monitoring window."
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        ClientState.Login += ScheduleBackgroundCheck;
        ClientState.ClassJobChanged += OnClassJobChanged;
        Framework.Update += OnFrameworkUpdate;

        if (ClientState.IsLoggedIn)
            ScheduleBackgroundCheck();

        Log.Information("GearWarden initialized successfully.");
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        ClientState.Login -= ScheduleBackgroundCheck;
        ClientState.ClassJobChanged -= OnClassJobChanged;
        Framework.Update -= OnFrameworkUpdate;

        WindowSystem.RemoveAllWindows();

        CommandManager.RemoveHandler(CommandName);
    }

    private void OnCommand(string command, string args)
    {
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
            nextBackgroundCheckUtc = null;
            MainWindow.CheckForWarnings(forceNotify: true);
        }
    }

}
