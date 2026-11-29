using System.ComponentModel;
using System.Numerics;

namespace AetherBags.Configuration;

public class GeneralSettings
{
    public InventoryStackMode StackMode { get; set; } = InventoryStackMode.AggregateByItemId;
    public bool AggregateUnstackableItems { get; set; } = true;
    public SearchMode SearchMode { get; set; } = SearchMode.Highlight;
    public bool DebugEnabled { get; set; } = false;
    public bool CompactPackingEnabled { get; set; } = true;
    public int CompactLookahead { get; set; } = 24;
    public bool CompactPreferLargestFit { get; set; } = true;
    public bool CompactStableInsert { get; set; } = true;
    public bool CompactPackingOncePerOpen { get; set; } = false;
    public bool OpenWithGameInventory { get; set; } = true;
    public bool HideGameInventory { get; set; } = false;
    public bool OpenSaddleBagsWithGameInventory { get; set; } = true;
    public bool HideGameSaddleBags { get; set; } = false;
    public bool OpenRetainerWithGameInventory { get; set; } = true;
    public bool HideGameRetainer { get; set; } = false;
    public bool OpenArmouryWithGameInventory { get; set; } = true;
    public bool HideGameArmoury { get; set; } = false;
    public bool OpenCompanyChestWithGameInventory { get; set; } = true;
    public bool HideGameCompanyChest { get; set; } = false;
    public ArmouryPart ArmouryPart { get; set; } = ArmouryPart.MainHand;
    public ArmouryGrouping ArmouryGrouping { get; set; } = ArmouryGrouping.ByRole;
    public bool ShowCategoryItemCount { get; set; } = false;
    public bool LinkItemEnabled { get; set; } = true;
    public bool AnimationEnabled { get; set; } = false;
    public bool FrameBatchingEnabled { get; set; } = true;
    public int SearchDelay { get; set; } = 150;
    public bool ShowRecentlyLooted { get; set; } = true;
    public bool HighlightRecentlyLootedItems { get; set; } = false;
    public Vector4 RecentlyLootedHighlightColor { get; set; } = new(0.9f, 0.7f, 0.2f, 0.4f);
    public bool UseUnifiedExternalCategories { get; set; } = true;
    public string Language { get; set; } = "Auto";
    public StyleSettings Style { get; set; } = new();

    // Material Design 3 (RebornMaterial) appearance settings.
    public Vector4 M3AccentColor { get; set; } = new(0.357f, 0.655f, 0.718f, 1f);
    public float M3TextScale { get; set; } = 1f;
    public float M3ElementScale { get; set; } = 1f;
    public float M3PaddingScale { get; set; } = 1f;
    public float M3MotionScale { get; set; } = 1f;
    public bool M3CompactLayout { get; set; } = false;
    public bool M3InlineDescriptions { get; set; } = true;
    public bool M3IconSidebar { get; set; } = false;
    public InventoryWindowSizingSettings InventoryWindowSizing { get; set; } = InventoryWindowSizingDefaults.Create(InventoryWindowSizingLimits.Inventory);
    public InventoryWindowSizingSettings SaddleBagWindowSizing { get; set; } = InventoryWindowSizingDefaults.Create(InventoryWindowSizingLimits.SaddleBag);
    public InventoryWindowSizingSettings RetainerWindowSizing { get; set; } = InventoryWindowSizingDefaults.Create(InventoryWindowSizingLimits.Retainer);
    public InventoryWindowSizingSettings ArmouryWindowSizing { get; set; } = InventoryWindowSizingDefaults.Create(InventoryWindowSizingLimits.Armoury);
    public InventoryWindowSizingSettings CompanyChestWindowSizing { get; set; } = InventoryWindowSizingDefaults.Create(InventoryWindowSizingLimits.CompanyChest);
}

public enum InventoryStackMode : byte
{
    [Description("Split Stacks (Game Default)")]
    NaturalStacks = 0,

    [Description("Merge Stacks (By Item ID)")]
    AggregateByItemId = 1,
}

public enum SearchMode : byte
{
    [Description("Filter (Hide non-matches)")]
    Filter = 0,

    [Description("Highlight (Dim non-matches)")]
    Highlight = 1,
}