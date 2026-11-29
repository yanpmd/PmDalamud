using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AetherBags.Addons;
using AetherBags.Configuration;
using AetherBags.Helpers;
using AetherBags.Helpers.Import;
using AetherBags.Inventory;
using AetherBags.IPC.ExternalCategorySystem;
using AetherBags.Monitoring;
using AetherBags.Tags;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;
using RebornMaterial;

namespace AetherBags.ImGuiUi;

/// <summary>
/// Full ImGui replacement for AddonConfigurationWindow. All four tabs edit the
/// same System.Config objects as the old KamiToolKit window; no native nodes.
/// </summary>
public sealed class SettingsWindow : M3Window, IDisposable
{
    private readonly WindowSystem _windowSystem;
    private readonly KeybindCaptureWindow _keybindCapture;
    private bool _disposed;
    private int _newCurrencyId;

    private enum SettingsPage { General, Categories, Currency, Keybinds, Appearance }
    private SettingsPage _page = SettingsPage.General;

    private static readonly M3ColorChoice[] AccentChoices =
    [
        new("Reborn teal", M3ColorMath.FromRgb(0x5BA7B7)),
        new("Ocean", M3ColorMath.FromRgb(0x2F6DB5)),
        new("Teal", M3ColorMath.FromRgb(0x00897B)),
        new("Forest", M3ColorMath.FromRgb(0x3E8E41)),
        new("Amber", M3ColorMath.FromRgb(0xC98A00)),
        new("Violet", M3ColorMath.FromRgb(0x7E57C2)),
        new("Crimson", M3.DefaultSeed),
    ];

    private static readonly string[] LanguageNames = SystemConfiguration.Languages
        .Select(l => l.code switch
        {
            "Auto" => Localization.Get("Lang.Auto"),
            "en" => Localization.Get("Lang.English"),
            _ => Localization.Get("Lang.ChineseSimplified"),
        }).ToArray();

    private static readonly (string key, InventoryWindowSizingSettings get, InventoryWindowSizingLimits limits)[] SizingRows =
    [
        ("Sizing.Inventory", null!, InventoryWindowSizingLimits.Inventory),
        ("Sizing.Saddlebags", null!, InventoryWindowSizingLimits.SaddleBag),
        ("Sizing.Retainers", null!, InventoryWindowSizingLimits.Retainer),
        ("Sizing.Armoury", null!, InventoryWindowSizingLimits.Armoury),
        ("Sizing.CompanyChest", null!, InventoryWindowSizingLimits.CompanyChest),
    ];

    protected override string Title => Localization.Get("Window.Config");

    public SettingsWindow(WindowSystem windowSystem, KeybindCaptureWindow keybindCapture)
        : base("AetherBagsEx Settings###AetherBagsExSettings")
    {
        _windowSystem = windowSystem;
        _windowSystem.AddWindow(this);
        _keybindCapture = keybindCapture;
        Size = new Vector2(760, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        IsOpen = false;
    }

    public void ToggleWindow()
    {
        IsOpen = !IsOpen;
        if (IsOpen) BringToFront();
    }

    public override void OnClose()
    {
        Util.SaveConfig(System.Config);
    }

    public override void Draw()
    {
        DrawShell();

        var iconsOnly = System.Config.General.M3IconSidebar;
        var navWidth = (iconsOnly ? 64f : 180f) * M3.Scale;
        ImGui.BeginChild("##settingsNav", new Vector2(navWidth, 0), false, ImGuiWindowFlags.NoScrollbar);
        ImGui.Dummy(new Vector2(0, M3.Space1));

        if (!iconsOnly)
        {
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + M3.Space2);
            ImGui.TextUnformatted("AetherBagsEx");
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + M3.Space2);
            ImGui.TextDisabled($"v{typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}");
            ImGui.Dummy(new Vector2(0, M3.Space1));
        }

        var items = new M3NavItem[]
        {
            new("general", Localization.Get("Tab.General"), FontAwesomeIcon.SlidersH, _page == SettingsPage.General),
            new("categories", Localization.Get("Tab.Categories"), FontAwesomeIcon.Tags, _page == SettingsPage.Categories),
            new("currency", Localization.Get("Tab.Currency"), FontAwesomeIcon.Coins, _page == SettingsPage.Currency),
            new("keybinds", Localization.Get("Tab.Keybinds"), FontAwesomeIcon.Keyboard, _page == SettingsPage.Keybinds),
            new("appearance", Localization.Get("Tab.Appearance"), FontAwesomeIcon.PaintBrush, _page == SettingsPage.Appearance),
        };

        if (M3Navigation.Draw("settings_nav", items, !iconsOnly, iconsOnly) is { } clicked)
        {
            _page = clicked switch
            {
                "categories" => SettingsPage.Categories,
                "currency" => SettingsPage.Currency,
                "keybinds" => SettingsPage.Keybinds,
                "appearance" => SettingsPage.Appearance,
                _ => SettingsPage.General,
            };
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("##settingsContent", Vector2.Zero, false);
        switch (_page)
        {
            case SettingsPage.Categories: DrawCategories(); break;
            case SettingsPage.Currency: DrawCurrency(); break;
            case SettingsPage.Keybinds: DrawKeybinds(); break;
            case SettingsPage.Appearance: DrawAppearance(); break;
            default: DrawGeneral(); break;
        }
        ImGui.EndChild();
    }

    private void DrawGeneral()
    {
        DrawImportExport();

        ImGui.Separator();
        DrawFunctional();

        ImGui.Separator();
        DrawLayout();

        ImGui.Separator();
        DrawDtr();

        ImGui.Separator();
        ImGuiControls.Checkbox(Localization.Get("General.DebugMode"), () => System.Config.General.DebugEnabled,
            value => System.Config.General.DebugEnabled = value, ImGuiControls.Save);

        ImGuiControls.Combo(Localization.Get("Settings.Language"),
            () => System.Config.General.Language ?? "Auto",
            value =>
            {
                System.Config.General.Language = value;
                Util.SaveConfig(System.Config);
                Localization.Load(System.Config.GetLanguageCode());
            },
            SystemConfiguration.Languages.Select(l => l.code).ToArray());
    }

    private void DrawImportExport()
    {
        if (ImGuiControls.Button("##importConfig", Localization.Get("ImportExport.ImportTooltip"), FontAwesomeIcon.FileImport) &&
            Services.KeyState[VirtualKey.SHIFT])
            ImportExportResetHelper.TryImportConfigFromClipboard();

        ImGui.SameLine();
        if (ImGuiControls.Button("##exportConfig", Localization.Get("ImportExport.ExportTooltip"), FontAwesomeIcon.FileExport))
            ImportExportResetHelper.TryExportConfigToClipboard(System.Config);

        ImGui.SameLine();
        if (ImGuiControls.Button("##resetConfig", Localization.Get("ImportExport.Reset"), FontAwesomeIcon.Undo, M3ButtonStyle.Text))
        {
            InventoryOrchestrator.CloseAll();
            ImportExportResetHelper.TryResetConfig();
            IsOpen = false;
        }
    }

    private void DrawFunctional()
    {
        if (!ImGui.CollapsingHeader(Localization.Get("Functional.Title")))
            return;

        var g = System.Config.General;
        ImGuiControls.Checkbox(Localization.Get("Functional.AutoOpenInventory"), () => g.OpenWithGameInventory,
            v => g.OpenWithGameInventory = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.HideGameInventory"), () => g.HideGameInventory,
            v => g.HideGameInventory = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Functional.AutoOpenSaddleBags"), () => g.OpenSaddleBagsWithGameInventory,
            v => g.OpenSaddleBagsWithGameInventory = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.HideGameSaddleBags"), () => g.HideGameSaddleBags,
            v => g.HideGameSaddleBags = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Functional.AutoOpenRetainer"), () => g.OpenRetainerWithGameInventory,
            v => g.OpenRetainerWithGameInventory = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.HideGameRetainer"), () => g.HideGameRetainer,
            v => g.HideGameRetainer = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Functional.AutoOpenArmoury"), () => g.OpenArmouryWithGameInventory,
            v => g.OpenArmouryWithGameInventory = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.HideGameArmoury"), () => g.HideGameArmoury,
            v => g.HideGameArmoury = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.ArmouryGrouping"), () => g.ArmouryGrouping == ArmouryGrouping.BySlot,
            v => g.ArmouryGrouping = v ? ArmouryGrouping.BySlot : ArmouryGrouping.ByRole, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Functional.AutoOpenCompanyChest"), () => g.OpenCompanyChestWithGameInventory,
            v =>
            {
                g.OpenCompanyChestWithGameInventory = v;
                if (!v) g.HideGameCompanyChest = false;
            }, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.HideGameCompanyChest"), () => g.HideGameCompanyChest,
            v => g.HideGameCompanyChest = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Functional.LinkItems"), () => g.LinkItemEnabled,
            v => g.LinkItemEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Functional.EnableAnimation"), () => g.AnimationEnabled,
            v => g.AnimationEnabled = v, ImGuiControls.Save);
        ImGuiControls.Checkbox(Localization.Get("Functional.EnableFrameBatching"), () => g.FrameBatchingEnabled,
            v => g.FrameBatchingEnabled = v, ImGuiControls.Save);

        ImGuiControls.EnumCombo(Localization.Get("Functional.SearchMode"), () => g.SearchMode,
            v => g.SearchMode = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.EnumCombo(Localization.Get("Functional.StackMode"), () => g.StackMode,
            v => g.StackMode = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.IndentedCheckbox(Localization.Get("Functional.CombineUnstackable"), () => g.AggregateUnstackableItems,
            v => g.AggregateUnstackableItems = v, ImGuiControls.SaveAndRefresh);
    }

    private void DrawLayout()
    {
        if (!ImGui.CollapsingHeader(Localization.Get("Layout.Title")))
            return;

        var g = System.Config.General;

        var presetIndex = (int)StylePresets.GetConfiguredPreset();
        var presetNames = StylePresets.Items.Select(i => Localization.Get(i.nameKey)).ToArray();
        if (ImGui.Combo(Localization.Get("Style.Title"), ref presetIndex, presetNames, presetNames.Length))
            StylePresets.Apply(StylePresets.Items[presetIndex].preset);
        ImGui.TextWrapped(Localization.Get("Style.Hint"));

        DrawSizing();

        ImGuiControls.Checkbox(Localization.Get("Layout.ShowRecentlyLooted"), () => g.ShowRecentlyLooted,
            v => g.ShowRecentlyLooted = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Layout.HighlightRecentlyLooted"), () => g.HighlightRecentlyLootedItems,
            v => g.HighlightRecentlyLootedItems = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Color(Localization.Get("Layout.HighlightColor"), () => g.RecentlyLootedHighlightColor,
            v => g.RecentlyLootedHighlightColor = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("Layout.ShowCategoryItemAmount"), () => g.ShowCategoryItemCount,
            v => g.ShowCategoryItemCount = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Layout.UseCompactPacking"), () => g.CompactPackingEnabled,
            v => g.CompactPackingEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Layout.CompactOncePerOpen"), () => g.CompactPackingOncePerOpen,
            v => g.CompactPackingOncePerOpen = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Layout.PreferLargestFit"), () => g.CompactPreferLargestFit,
            v => g.CompactPreferLargestFit = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("Layout.UseStableInsert"), () => g.CompactStableInsert,
            v => g.CompactStableInsert = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Slider(Localization.Get("Layout.CompactLookahead"), () => g.CompactLookahead,
            v => g.CompactLookahead = v, 0, 175, ImGuiControls.SaveAndRefresh);
    }

    private void DrawSizing()
    {
        if (!ImGui.CollapsingHeader(Localization.Get("Sizing.Title")))
            return;

        var g = System.Config.General;
        var settings = new[]
        {
            g.InventoryWindowSizing, g.SaddleBagWindowSizing, g.RetainerWindowSizing,
            g.ArmouryWindowSizing, g.CompanyChestWindowSizing,
        };

        for (var i = 0; i < settings.Length; i++)
        {
            ImGui.PushID(i);
            if (ImGui.CollapsingHeader(Localization.Get(SizingRows[i].key)))
            {
                var s = settings[i];
                ImGuiControls.EnumCombo(Localization.Get("Common.None"), () => s.Mode,
                    v => s.Mode = v, ImGuiControls.SaveAndRefresh);

                if (s.Mode is InventoryWindowSizingMode.Fixed or InventoryWindowSizingMode.CustomBounds)
                {
                    ImGuiControls.InputInt(Localization.Get("Common.Max") + " W", () => s.FixedWidth, v => s.FixedWidth = v, ImGuiControls.SaveAndRefresh);
                    ImGuiControls.InputInt(Localization.Get("Common.Max") + " H", () => s.FixedHeight, v => s.FixedHeight = v, ImGuiControls.SaveAndRefresh);
                }

                if (s.Mode == InventoryWindowSizingMode.CustomBounds)
                {
                    ImGuiControls.InputInt(Localization.Get("Common.Min") + " W", () => s.MinWidth, v => s.MinWidth = v, ImGuiControls.SaveAndRefresh);
                    ImGuiControls.InputInt(Localization.Get("Common.Max") + " W", () => s.MaxWidth, v => s.MaxWidth = v, ImGuiControls.SaveAndRefresh);
                    ImGuiControls.InputInt(Localization.Get("Common.Min") + " H", () => s.MinHeight, v => s.MinHeight = v, ImGuiControls.SaveAndRefresh);
                    ImGuiControls.InputInt(Localization.Get("Common.Max") + " H", () => s.MaxHeight, v => s.MaxHeight = v, ImGuiControls.SaveAndRefresh);
                }
            }
            ImGui.PopID();
        }
    }

    private void DrawDtr()
    {
        if (!ImGui.CollapsingHeader(Localization.Get("Dtr.Title")))
            return;

        var dtr = System.Config.Dtr;
        ImGuiControls.Checkbox(Localization.Get("Dtr.ShowSlotUsage"), () => dtr.Enabled,
            v =>
            {
                dtr.Enabled = v;
                System.DtrService.UpdateBar();
            }, ImGuiControls.Save);

        ImGuiControls.InputText(Localization.Get("Dtr.FormatString"), () => dtr.FormatString,
            v => dtr.FormatString = v, changed: () =>
            {
                System.DtrService.UpdateBar();
                ImGuiControls.Save();
            });

        ImGui.TextWrapped(Localization.Get("Dtr.Examples"));
        ImGui.TextWrapped(Localization.Get("Dtr.InsertTag"));

        var keys = DtrTagDefinitions.GetKeys();
        var names = keys.Select(k => Localization.Get($"Dtr.Tag.{k}")).ToArray();
        var tagIndex = 0;
        if (ImGui.Combo("##dtrTag", ref tagIndex, names, names.Length))
        {
            var template = DtrTagDefinitions.Templates[keys[tagIndex]];
            if (!string.IsNullOrEmpty(template))
                dtr.FormatString += template;
            ImGuiControls.Save();
        }

        if (ImGuiControls.Button("##dtrReset", Localization.Get("Dtr.ResetFormat"), FontAwesomeIcon.Undo, M3ButtonStyle.Text))
        {
            dtr.FormatString = DtrSettings.DefaultFormatString;
            System.DtrService.UpdateBar();
            ImGuiControls.Save();
        }
    }

    private void DrawCategories()
    {
        var c = System.Config.Categories;
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.CategoriesEnabled"), () => c.CategoriesEnabled, v => c.CategoriesEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.GameCategories"), () => c.GameCategoriesEnabled, v => c.GameCategoriesEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.UserCategories"), () => c.UserCategoriesEnabled, v => c.UserCategoriesEnabled = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.BisBuddy"), () => c.BisBuddyEnabled, v => c.BisBuddyEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.EnumCombo(Localization.Get("CategoryConfig.FilterDisplayMode"), () => c.BisBuddyMode, v => c.BisBuddyMode = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.AllaganToolsFilters"), () => c.AllaganToolsCategoriesEnabled, v => c.AllaganToolsCategoriesEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.EnumCombo(Localization.Get("CategoryConfig.FilterDisplayMode") + " (Allagan)", () => c.AllaganToolsFilterMode, v => c.AllaganToolsFilterMode = v, ImGuiControls.SaveAndRefresh);

        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.Crystals"), () => c.CrystalsEnabled, v => c.CrystalsEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.KeyItems"), () => c.KeyItemsEnabled, v => c.KeyItemsEnabled = v, ImGuiControls.SaveAndRefresh);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.BlankMiscName"), () => c.BlankMiscCategoryName, v => c.BlankMiscCategoryName = v, ImGuiControls.SaveAndRefresh);

        ImGui.Separator();
        DrawDefaultSort(c);

        ImGui.Separator();
        DrawSourceOrder(c);

        ImGui.Separator();
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.ShowBuiltInSources"), () => c.ShowBuiltInSourcesInConfig, v => c.ShowBuiltInSourcesInConfig = v, ImGuiControls.Save);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.ShowExternalSources"), () => c.ShowExternalSourcesInConfig, v => c.ShowExternalSourcesInConfig = v, ImGuiControls.Save);
        ImGuiControls.Checkbox(Localization.Get("CategoryConfig.ShowGameCategories"), () => c.ShowGameCategoriesInConfig, v => c.ShowGameCategoriesInConfig = v, ImGuiControls.Save);

        ImGui.Separator();
        if (ImGuiControls.Button("##configureCategories", Localization.Get("CategoryConfig.ConfigureCategories"), FontAwesomeIcon.Cog))
            System.CategoryConfigWindow.ToggleWindow();

        ImGui.SameLine();
        if (ImGuiControls.Button("##exportCategories", Localization.Get("ImportExport.ExportTooltip"), FontAwesomeIcon.FileExport))
            CategoryImportExport.ExportAllCategoriesToClipboard(c.UserCategories);

        ImGui.SameLine();
        if (ImGuiControls.Button("##importCategories", Localization.Get("ImportExport.ImportTooltip"), FontAwesomeIcon.FileImport) &&
            Services.KeyState[VirtualKey.SHIFT])
        {
            CategoryImportExport.ImportAllCategoriesFromClipboard(System.Config, true);
            InventoryOrchestrator.RefreshAll(updateMaps: true);
            System.CategoryConfigWindow.Refresh();
        }

        ImGui.SameLine();
        if (ImGuiControls.Button("##resetCategories", Localization.Get("ImportExport.Reset"), FontAwesomeIcon.Undo, M3ButtonStyle.Text))
        {
            CategoryImportExport.ResetAllCategories(System.Config);
            InventoryOrchestrator.RefreshAll(updateMaps: true);
            System.CategoryConfigWindow.Refresh();
        }
    }

    private void DrawDefaultSort(CategorySettings c)
    {
        ImGui.TextWrapped(Localization.Get("ItemSort.DefaultPriority"));
        for (var i = 0; i < c.DefaultItemSortCriteria.Count; i++)
        {
            ImGui.PushID(i);
            var criterion = c.DefaultItemSortCriteria[i];
            var field = (int)criterion.Field;
            var direction = (int)criterion.Direction;
            if (ImGui.Combo("##field", ref field, CategoryConfigWindow.SortFieldNamesPublic, CategoryConfigWindow.SortFieldNamesPublic.Length))
            {
                criterion.Field = (ItemSortField)field;
                c.DefaultItemSortCriteria[i] = criterion;
                ImGuiControls.SaveAndRefresh();
            }
            ImGui.SameLine();
            if (ImGui.Combo("##dir", ref direction, CategoryConfigWindow.SortDirectionNamesPublic, CategoryConfigWindow.SortDirectionNamesPublic.Length))
            {
                criterion.Direction = (SortDirection)direction;
                c.DefaultItemSortCriteria[i] = criterion;
                ImGuiControls.SaveAndRefresh();
            }
            ImGui.PopID();
        }
    }

    private void DrawSourceOrder(CategorySettings c)
    {
        ImGui.TextWrapped(Localization.Get("CategorySourceOrder.Title"));
        for (var i = 0; i < c.CategorySourceDisplayOrder.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.Button("^") && i > 0)
            {
                (c.CategorySourceDisplayOrder[i - 1], c.CategorySourceDisplayOrder[i]) =
                    (c.CategorySourceDisplayOrder[i], c.CategorySourceDisplayOrder[i - 1]);
                ImGui.PopID();
                break;
            }
            ImGui.SameLine();
            ImGui.TextUnformatted(c.CategorySourceDisplayOrder[i]);
            ImGui.PopID();
        }
    }

    private void DrawCurrency()
    {
        var c = System.Config.Currency;
        void Refresh() => System.AddonInventoryWindow.ManualCurrencyRefresh();

        ImGuiControls.Checkbox(Localization.Get("Currency.ShowCurrency"), () => c.Enabled, v => c.Enabled = v, Refresh);
        ImGuiControls.Color(Localization.Get("Currency.DefaultColor"), () => c.DefaultColor, v => c.DefaultColor = v, Refresh);

        ImGuiControls.Checkbox(Localization.Get("Currency.ColorWeeklyCap"), () => c.ColorWhenCapped, v => c.ColorWhenCapped = v, Refresh);
        ImGuiControls.Color(Localization.Get("Currency.CappedColor"), () => c.CappedColor, v => c.CappedColor = v, Refresh);

        ImGuiControls.Checkbox(Localization.Get("Currency.ColorMaxCapacity"), () => c.ColorWhenLimited, v => c.ColorWhenLimited = v, Refresh);
        ImGuiControls.Color(Localization.Get("Currency.LimitColor"), () => c.LimitColor, v => c.LimitColor = v, Refresh);

        ImGui.Separator();
        ImGui.TextWrapped(Localization.Get("Currency.DisplayedCurrencies"));

        for (var i = 0; i < c.DisplayedCurrencies.Count; i++)
        {
            ImGui.PushID(i);
            var id = c.DisplayedCurrencies[i];
            ImGui.TextUnformatted($"{ResolveCurrencyName(id)}  [{id}]");
            ImGui.SameLine();
            if (ImGui.Button("x"))
            {
                c.DisplayedCurrencies.RemoveAt(i);
                ImGuiControls.Save();
                Refresh();
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }

        ImGui.SetNextItemWidth(180);
        ImGui.InputInt("##newCurrencyId", ref _newCurrencyId);
        ImGui.SameLine();
        if (ImGuiControls.Button("##addCurrency", Localization.Get("Common.Add"), FontAwesomeIcon.Plus) && _newCurrencyId >= 0)
        {
            AddCurrency((uint)_newCurrencyId);
            _newCurrencyId = 0;
        }
        ImGui.TextWrapped($"  {ResolveCurrencyName((uint)Math.Max(0, _newCurrencyId))}");

        if (ImGuiControls.Button("##quickGil", Localization.Get("Currency.QuickAddGil")))
            AddCurrency(1);
        ImGui.SameLine();
        if (ImGuiControls.Button("##quickLimited", Localization.Get("Currency.QuickAddLimited")))
            AddCurrency(CurrencySettings.LimitedTomestoneId);
        ImGui.SameLine();
        if (ImGuiControls.Button("##quickNonLimited", Localization.Get("Currency.QuickAddNonLimited")))
            AddCurrency(CurrencySettings.NonLimitedTomestoneId);
    }

    private void AddCurrency(uint id)
    {
        var c = System.Config.Currency;
        if (c.DisplayedCurrencies.Contains(id))
        {
            Services.NotificationManager.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
            {
                Content = Localization.F("Currency.AlreadyAdded", ResolveCurrencyName(id)),
                Type = Dalamud.Interface.ImGuiNotification.NotificationType.Info,
            });
            return;
        }

        c.DisplayedCurrencies.Add(id);
        ImGuiControls.Save();
        System.AddonInventoryWindow.ManualCurrencyRefresh();
    }

    private static string ResolveCurrencyName(uint id)
    {
        if (id == CurrencySettings.LimitedTomestoneId)
            return Localization.Get("Currency.CurrentLimitedTomestone");
        if (id == CurrencySettings.NonLimitedTomestoneId)
            return Localization.Get("Currency.CurrentNonLimitedTomestone");

        var sheet = Services.DataManager.GetExcelSheet<Item>();
        if (sheet is not null && sheet.TryGetRow(id, out var row))
            return row.Name.ToString();

        return Localization.Get("Common.Unknown");
    }

    private void DrawAppearance()
    {
        var g = System.Config.General;

        // Accent color row with preset swatches (last is custom).
        var accent = g.M3AccentColor;
        if (M3Widgets.RowColorChoices(Localization.Get("Appearance.AccentColor") + "###accentColor", ref accent,
                AccentChoices, Localization.Get("Appearance.AccentColorTooltip")))
        {
            g.M3AccentColor = accent;
            ImGuiControls.Save();
        }

        DrawFloatScale(Localization.Get("Appearance.TextScale"), Localization.Get("Appearance.TextScaleTooltip"),
            () => g.M3TextScale, v => g.M3TextScale = v, 0.75f, 2f);
        DrawFloatScale(Localization.Get("Appearance.ControlScale"), Localization.Get("Appearance.ControlScaleTooltip"),
            () => g.M3ElementScale, v => g.M3ElementScale = v, 0.75f, 2f);
        DrawFloatScale(Localization.Get("Appearance.Spacing"), Localization.Get("Appearance.SpacingTooltip"),
            () => g.M3PaddingScale, v => g.M3PaddingScale = v, 0.5f, 2f);
        DrawFloatScale(Localization.Get("Appearance.AnimationLength"), Localization.Get("Appearance.AnimationLengthTooltip"),
            () => g.M3MotionScale, v => g.M3MotionScale = v, 0f, 2f);

        DrawToggleRow(Localization.Get("Appearance.CompactLayout"), Localization.Get("Appearance.CompactLayoutTooltip"),
            () => g.M3CompactLayout, v => g.M3CompactLayout = v);
        DrawToggleRow(Localization.Get("Appearance.InlineDescriptions"), Localization.Get("Appearance.InlineDescriptionsTooltip"),
            () => g.M3InlineDescriptions, v => g.M3InlineDescriptions = v);
        DrawToggleRow(Localization.Get("Appearance.IconSidebar"), Localization.Get("Appearance.IconSidebarTooltip"),
            () => g.M3IconSidebar, v => g.M3IconSidebar = v);

        ImGui.Spacing();
        var sizesDefault = Math.Abs(g.M3TextScale - 1f) < 0.001f && Math.Abs(g.M3ElementScale - 1f) < 0.001f
                           && Math.Abs(g.M3PaddingScale - 1f) < 0.001f && Math.Abs(g.M3MotionScale - 1f) < 0.001f;
        if (M3Widgets.Button("##resetSizes", Localization.Get("Appearance.ResetSizes"), M3ButtonStyle.Text,
                FontAwesomeIcon.Undo, enabled: !sizesDefault))
        {
            g.M3TextScale = 1f;
            g.M3ElementScale = 1f;
            g.M3PaddingScale = 1f;
            g.M3MotionScale = 1f;
            ImGuiControls.Save();
        }
    }

    private void DrawFloatScale(string label, string supporting, Func<float> get, Action<float> set, float min, float max)
    {
        var value = get();
        var row = M3SettingRow.Begin(label, supporting, new Vector2(200f * M3.Scale, M3Widgets.ComboHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        if (M3Widgets.Slider($"##{label}", ref value, min, max, $"{value:F2}x", 200f * M3.Scale))
        {
            set(value);
            ImGuiControls.Save();
        }
        M3SettingRow.End(row);
    }

    private void DrawToggleRow(string label, string supporting, Func<bool> get, Action<bool> set)
    {
        var value = get();
        var row = M3SettingRow.Begin(label, supporting, M3Widgets.SwitchSize());
        ImGui.SetCursorScreenPos(row.ControlPosition);
        if (M3Widgets.Switch($"##{label}", ref value))
        {
            set(value);
            ImGuiControls.Save();
        }
        M3SettingRow.End(row);
    }

    private void DrawKeybinds()
    {
        var k = System.Config.Keybinds;
        DrawKeybindRow(Localization.Get("Keybind.FocusSearchBar"), () => k.SearchFocusEnabled,
            v => k.SearchFocusEnabled = v, k.SearchFocusKeybind, b => k.SearchFocusKeybind = b);
        DrawKeybindRow(Localization.Get("Keybind.OpenBagsFocusSearch"), () => k.OpenBagsEnabled,
            v => k.OpenBagsEnabled = v, k.OpenBagsKeybind, b => k.OpenBagsKeybind = b);
        DrawKeybindRow(Localization.Get("Keybind.OpenSaddlebagsFocusSearch"), () => k.OpenSaddlebagsEnabled,
            v => k.OpenSaddlebagsEnabled = v, k.OpenSaddlebagsKeybind, b => k.OpenSaddlebagsKeybind = b);
    }

    private void DrawKeybindRow(string label, Func<bool> getEnabled, Action<bool> setEnabled,
        Keybind keybind, Action<Keybind> setKeybind)
    {
        ImGui.PushID(label);
        ImGuiControls.Checkbox(label, getEnabled, setEnabled, ImGuiControls.Save);
        ImGui.SameLine();
        if (ImGuiControls.Button("##capture", keybind.ToString(), FontAwesomeIcon.Keyboard))
        {
            _keybindCapture.OnKeybindChanged = value =>
            {
                setKeybind(value);
                ImGuiControls.Save();
            };
            _keybindCapture.Open(keybind);
        }
        ImGui.SameLine();
        ImGui.TextUnformatted(label);
        ImGui.PopID();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _windowSystem.RemoveWindow(this);
        GC.SuppressFinalize(this);
    }
}
