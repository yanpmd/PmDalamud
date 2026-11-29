using System.Numerics;
using AetherBags.Addons;
using AetherBags.Commands;
using AetherBags.Configuration;
using AetherBags.Helpers;
using AetherBags.Hooks;
using AetherBags.ImGuiUi;
using AetherBags.Inventory.Context;
using AetherBags.IPC;
using AetherBags.IPC.AetherBagsAPI;
using AetherBags.Monitoring;
using AetherBags.Nodes.Style;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using KamiToolKit;

namespace AetherBags;

public class Plugin : IDalamudPlugin
{
    private readonly CommandHandler _commandHandler;
    private readonly InventoryHooks _inventoryHooks;
    private readonly GlobalKeybindHandler _globalKeybindHandler;
    private readonly InventoryMonitor inventoryMonitor;
    private readonly WindowSystem _windowSystem;
    private readonly M3UiService _m3Ui;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();

        System.Config = Util.LoadConfigOrDefault();

        Localization.Load(System.Config.GetLanguageCode());

        BackupHelper.DoConfigBackup(pluginInterface);

        KamiToolKitLibrary.Initialize(pluginInterface, "AetherBagsEx");

        System.IPC = new IPCService();
        System.IPC.RefreshExternalSources();
        ItemContextMenuHandler.Initialize();
        System.LootedItemsTracker = new LootedItemsTracker();

        System.AddonInventoryWindow = new AddonInventoryWindow
        {
            InternalName = "AetherBagsEx_MainBags",
            Title = Localization.Get("Window.Inventory"),
            Size = new Vector2(750, 750),
            CreateWindowNode = CreateBagWindowNode,
        };

        System.AddonSaddleBagWindow = new AddonSaddleBagWindow
        {
            InternalName = "AetherBagsEx_SaddleBag",
            Title = Localization.Get("Window.SaddleBag"),
            Size = new Vector2(750, 750),
            CreateWindowNode = CreateBagWindowNode,
        };

        System.AddonRetainerWindow = new AddonRetainerWindow
        {
            InternalName = "AetherBagsEx_Retainer",
            Title = Localization.Get("Window.Retainer"),
            Size = new Vector2(750, 750),
            CreateWindowNode = CreateBagWindowNode,
        };

        System.AddonArmouryWindow = new AddonArmouryWindow
        {
            InternalName = "AetherBagsEx_Armoury",
            Title = Localization.Get("Window.Armoury"),
            Size = new Vector2(760, 750),
            CreateWindowNode = CreateBagWindowNode,
        };

        System.AddonCompanyChestWindow = new AddonCompanyChestWindow
        {
            InternalName = "AetherBagsEx_CompanyChest",
            Title = Localization.Get("Window.CompanyChest"),
            Size = new Vector2(750, 750),
            CreateWindowNode = CreateBagWindowNode,
        };

        _m3Ui = new M3UiService(pluginInterface);

        Services.PluginInterface.UiBuilder.OpenMainUi += System.AddonInventoryWindow.Toggle;

        _windowSystem = new WindowSystem("AetherBagsEx");
        var keybindCapture = new KeybindCaptureWindow(_windowSystem);
        System.CategoryConfigWindow = new CategoryConfigWindow(_windowSystem);
        System.SettingsWindow = new SettingsWindow(_windowSystem, keybindCapture);
        System.ChangelogWindow = new ChangelogWindow(_windowSystem);
        Services.PluginInterface.UiBuilder.OpenConfigUi += System.SettingsWindow.ToggleWindow;
        Services.PluginInterface.UiBuilder.Draw += DrawUi;

        System.AetherBagsAPI = new AetherBagsIPCProvider();

        _commandHandler = new CommandHandler();

        Services.ClientState.Login += OnLogin;
        Services.ClientState.Logout += OnLogout;

        if (Services.ClientState.IsLoggedIn) {
            Services.Framework.RunOnFrameworkThread(OnLogin);
        }

        _inventoryHooks = new InventoryHooks();
        _globalKeybindHandler = new GlobalKeybindHandler();
        System.DtrService = new DtrService();
        inventoryMonitor = new InventoryMonitor();
    }

    private void DrawUi() => _windowSystem.Draw();

    /// <summary>
    /// The window chrome is built while the addon is being allocated, so the
    /// current style is read lazily on every open instead of once at startup.
    /// </summary>
    private static StyledWindowNode CreateStyledWindowNode() => new(StylePresets.Current);

    /// <summary>
    /// Same as <see cref="CreateStyledWindowNode"/> but without the window title,
    /// which only ever repeated the plugin name in the bag windows.
    /// </summary>
    private static StyledWindowNode CreateBagWindowNode() => new(StylePresets.Current) { HideTitle = true };

    public void Dispose()
    {
        // Unsubscribe first: while the plugin is being reloaded, these handlers
        // would otherwise keep firing on addons that get disposed below.
        Services.PluginInterface.UiBuilder.OpenMainUi   -= System.AddonInventoryWindow.Toggle;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= System.SettingsWindow.ToggleWindow;
        Services.PluginInterface.UiBuilder.Draw         -= DrawUi;
        Services.ClientState.Login                     -= OnLogin;
        Services.ClientState.Logout                    -= OnLogout;

        RegexCache.Clear();

        InventoryAddonContextMenu.Close();
        ItemContextMenuHandler.Dispose();
        _inventoryHooks.Dispose();
        _globalKeybindHandler.Dispose();
        System.DtrService.Dispose();
        inventoryMonitor.Dispose();

        System.LootedItemsTracker.Dispose();
        System.AetherBagsAPI?.Dispose();
        System.IPC.Dispose();
        HighlightState.ClearAll();

        System.AddonInventoryWindow.Dispose();
        System.AddonSaddleBagWindow.Dispose();
        System.AddonRetainerWindow.Dispose();
        System.AddonArmouryWindow.Dispose();
        System.AddonCompanyChestWindow.Dispose();
        System.CategoryConfigWindow.Dispose();
        System.SettingsWindow.Dispose();
        System.ChangelogWindow.Dispose();
        _m3Ui.Dispose();

        Util.SaveConfig(System.Config);

        // KamiToolKit must be released on the main thread: it unhooks the native close callback and
        // reclaims the nodes it allocated. Dalamud does not guarantee that plugin disposal happens on
        // the framework thread, and KamiToolKit skips all cleanup when it is called from anywhere else.
        if (Dalamud.Utility.ThreadSafety.IsMainThread) {
            KamiToolKitLibrary.Dispose();
        }
        else {
            Services.Framework.RunOnFrameworkThread(KamiToolKitLibrary.Dispose);
        }
    }

    private void OnLogin()
    {
        System.Config = Util.LoadConfigOrDefault();
        Localization.Load(System.Config.GetLanguageCode());
        System.IPC.RefreshExternalSources();
        System.LootedItemsTracker.Enable();

        System.AddonInventoryWindow.DebugOpen();
    }

    private void OnLogout(int type, int code)
    {
        Util.SaveConfig(System.Config);
        System.LootedItemsTracker.Disable();
        System.AddonInventoryWindow.Close();
        System.AddonSaddleBagWindow.Close();
        System.AddonRetainerWindow.Close();
        System.AddonArmouryWindow.Close();
        System.AddonCompanyChestWindow.Close();
        System.CategoryConfigWindow.Close();
        System.SettingsWindow.IsOpen = false;
        System.ChangelogWindow.IsOpen = false;
    }
}