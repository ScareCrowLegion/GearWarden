using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using GearWarden.Windows;
using GearWarden.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace GearWarden;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService]
    internal static IPluginLog Log { get; private set; } = null!;

    [PluginService]
    internal static IGameInventory GameInventory { get; private set; } = null!;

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

        MainWindow = new MainWindow(DataService, WarningService, SharedGearService, lookupService, Configuration);

        WindowSystem.AddWindow(MainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the GearWarden equipment monitoring window."
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        Log.Information("GearWarden initialized successfully.");
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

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
}
