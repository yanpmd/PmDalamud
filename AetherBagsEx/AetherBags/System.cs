using AetherBags.Addons;
using AetherBags.Configuration;
using AetherBags.ImGuiUi;
using AetherBags.Inventory;
using AetherBags.IPC;
using AetherBags.IPC.AetherBagsAPI;
using AetherBags.Monitoring;

namespace AetherBags;

public static class System
{
    public static AddonInventoryWindow AddonInventoryWindow { get; set; } = null!;
    public static AddonSaddleBagWindow AddonSaddleBagWindow { get; set; } = null!;
    public static AddonRetainerWindow AddonRetainerWindow { get; set; } = null!;
    public static AddonArmouryWindow AddonArmouryWindow { get; set; } = null!;
    public static AddonCompanyChestWindow AddonCompanyChestWindow { get; set; } = null!;
    public static AddonConfigurationWindow AddonConfigurationWindow { get; set; } = null!;
    public static AddonChangelogWindow AddonChangelogWindow { get; set; } = null!;
    public static CategoryConfigWindow CategoryConfigWindow { get; set; } = null!;
    public static SettingsWindow SettingsWindow { get; set; } = null!;
    public static ChangelogWindow ChangelogWindow { get; set; } = null!;
    public static IPCService IPC { get; set; } = null!;
    public static AetherBagsIPCProvider? AetherBagsAPI { get; set; }
    public static SystemConfiguration Config { get; set; } = null!;
    public static LootedItemsTracker LootedItemsTracker { get; set; } = null!;
    public static DtrService DtrService { get; set; } = null!;
}