using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using AetherBags.Addons;
using AetherBags.Configuration;
using AetherBags.Helpers;
using AetherBags.Helpers.Import;
using AetherBags.Inventory;
using AetherBags.IPC.ExternalCategorySystem;
using AetherBags.Nodes.Configuration.Category;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;
using RebornMaterial;

namespace AetherBags.ImGuiUi;

/// <summary>
/// ImGui replacement for the KamiToolKit-based category configuration window.
/// ImGui owns all native interaction, so editing a category can never dispose a
/// component node while the game is still dispatching an event to it.
/// </summary>
public sealed class CategoryConfigWindow : M3Window, IDisposable
{
    private readonly WindowSystem _windowSystem;
    private readonly List<CategoryWrapper> _wrappers = new();

    private CategoryWrapper? _selected;
    private string _search = string.Empty;
    private string _newPattern = string.Empty;
    private int _newUintValue;
    private int _newRarity;
    private int _addSortField;
    private int _addSortDirection;
    private bool _disposed;

    internal static readonly string[] SortFieldNamesPublic = BuildEnumNames<ItemSortField>();
    internal static readonly string[] SortDirectionNamesPublic = BuildEnumNames<SortDirection>();
    private static readonly string[] SortFieldNames = SortFieldNamesPublic;
    private static readonly string[] SortDirectionNames = SortDirectionNamesPublic;
    private static readonly string[] ToggleNames = ["Ignored", "Allow", "Disallow"];

    protected override string Title => Localization.Get("CategoryConfig.WindowTitle");

    public CategoryConfigWindow(WindowSystem windowSystem)
        : base("AetherBagsEx Category Configuration###AetherBagsExCategoryConfig")
    {
        _windowSystem = windowSystem;
        _windowSystem.AddWindow(this);
        Size = new Vector2(950, 680);
        IsOpen = false;
        Refresh();
    }

    public void Refresh()
    {
        _wrappers.Clear();
        _wrappers.AddRange(CreateCategoryWrappers());

        if (_selected is not null && !_wrappers.Contains(_selected))
            _selected = null;
    }

    public void ToggleWindow()
    {
        IsOpen = !IsOpen;
        if (IsOpen)
        {
            BringToFront();
            Refresh();
        }
    }

    public void Close() => IsOpen = false;

    public override void Draw()
    {
        DrawShell();

        ImGui.BeginChild("##categoryList", new Vector2(240, 0), true);
        DrawCategoryList();
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("##categoryEditor", new Vector2(0, 0), true);
        DrawEditor();
        ImGui.EndChild();
    }

    private void DrawCategoryList()
    {
        ImGui.InputTextWithHint("##categorySearch", Localization.Get("Common.SearchPlaceholder"), ref _search, 128);
        ImGui.Separator();

        if (ImGui.BeginListBox("##categoryItems", new Vector2(-1, -30)))
        {
            for (var i = 0; i < _wrappers.Count; i++)
            {
                var wrapper = _wrappers[i];
                var label = wrapper.GetLabel();
                if (!string.IsNullOrWhiteSpace(_search) &&
                    !label.Contains(_search, StringComparison.OrdinalIgnoreCase))
                    continue;

                ImGui.PushID(i);
                if (ImGui.Selectable(label, ReferenceEquals(wrapper, _selected)))
                    _selected = wrapper;
                ImGui.PopID();
            }
            ImGui.EndListBox();
        }

        if (ImGuiControls.Button("##addCategory", Localization.Get("Common.Add"), FontAwesomeIcon.Plus))
            AddCategory();

        ImGui.SameLine();

        if (ImGuiControls.Button("##removeCategory", "Remove", FontAwesomeIcon.Trash, M3ButtonStyle.Text))
            RemoveCategory();
    }

    private void DrawEditor()
    {
        if (_selected is null)
        {
            ImGui.TextWrapped(Localization.Get("CategoryConfig.PleaseSelect"));
            return;
        }

        switch (_selected.Kind)
        {
            case CategoryWrapperKind.GeneralSettings:
                ImGui.TextWrapped(Localization.Get("CategoryWrapper.ConfigTag"));
                return;

            case CategoryWrapperKind.ExternalSource:
                ImGui.TextWrapped(_selected.Source?.DisplayName ?? string.Empty);
                ImGui.TextWrapped(_selected.Source?.IsBuiltIn == true
                    ? Localization.Get("CategoryWrapper.BuiltInSource")
                    : Localization.Get("CategoryWrapper.ExternalSource"));
                return;

            case CategoryWrapperKind.GameCategory:
                DrawGameCategory();
                return;
        }

        var definition = _selected.CategoryDefinition;
        if (definition is null)
            return;

        if (!string.IsNullOrEmpty(definition.OverrideSourceKey))
        {
            ImGui.TextColored(new Vector4(0.7f, 0.7f, 1f, 1f),
                "⊕ " + Localization.F("CategoryWrapper.Overrides",
                    CategoryWrapper.ResolveOverrideSourceName(definition.OverrideSourceKey)));
        }

        if (ImGui.CollapsingHeader(Localization.Get("Section.BasicSettings"), ImGuiTreeNodeFlags.DefaultOpen))
            DrawBasicSettings(definition);

        if (ImGui.CollapsingHeader(Localization.Get("Section.ItemOrdering")))
            DrawItemOrdering(definition);

        if (ImGui.CollapsingHeader(Localization.Get("Section.RangeFilters")))
            DrawRangeFilters(definition);

        if (ImGui.CollapsingHeader(Localization.Get("Section.StateFilters")))
            DrawStateFilters(definition);

        if (ImGui.CollapsingHeader(Localization.Get("Section.ListFilters")))
            DrawListFilters(definition);

        ImGui.Separator();

        if (ImGuiControls.Button("##exportCategory", Localization.Get("CategoryEdit.ExportTooltip"), FontAwesomeIcon.FileExport) &&
            Services.KeyState[Dalamud.Game.ClientState.Keys.VirtualKey.SHIFT])
        {
            CategoryImportExport.ExportCategoryToClipboard(definition);
        }

        ImGui.SameLine();

        if (ImGuiControls.Button("##importCategory", Localization.Get("CategoryEdit.ImportTooltip"), FontAwesomeIcon.FileImport) &&
            Services.KeyState[Dalamud.Game.ClientState.Keys.VirtualKey.SHIFT])
        {
            var imported = CategoryImportExport.ImportCategoryFromClipboard();
            if (imported is not null)
            {
                ApplyImported(definition, imported);
                Commit();
            }
        }
    }

    private void DrawGameCategory()
    {
        var id = _selected!.GameCategoryId;
        if (id is null)
            return;

        ImGui.TextWrapped(CategoryWrapper.ResolveGameCategoryName(id.Value));
        ImGui.TextWrapped(Localization.Get("CategoryWrapper.GameCategoryTag"));

        if (ImGuiControls.Button("##overrideCategory", "Override", FontAwesomeIcon.Cog) &&
            !System.Config.Categories.DisabledGameCategoryIds.Contains(id.Value))
        {
            var newCategory = new UserCategoryDefinition
            {
                Name = CategoryWrapper.ResolveGameCategoryName(id.Value),
                Order = System.Config.Categories.UserCategories.Count,
                OverrideSourceKey = CategoryOverrideKey.ForGameCategory(id.Value),
                Rules = new CategoryRuleSet
                {
                    AllowedUiCategoryIds = [id.Value],
                },
            };

            System.Config.Categories.UserCategories.Add(newCategory);
            System.Config.Categories.DisabledGameCategoryIds.Add(id.Value);
            Util.SaveConfig(System.Config);
            InventoryOrchestrator.RefreshAll(updateMaps: true);

            Refresh();
            _selected = _wrappers.FirstOrDefault(w =>
                w.Kind == CategoryWrapperKind.Override &&
                ReferenceEquals(w.CategoryDefinition, newCategory));
        }
    }

    private void DrawBasicSettings(UserCategoryDefinition definition)
    {
        var enabled = definition.Enabled;
        if (ImGui.Checkbox(Localization.Get("Common.Enabled"), ref enabled))
        {
            definition.Enabled = enabled;
            Commit();
        }
        var pinned = definition.Pinned;
        if (ImGui.Checkbox(Localization.Get("Common.Pinned"), ref pinned))
        {
            definition.Pinned = pinned;
            Commit();
        }

        DrawTextField(Localization.Get("CategoryEdit.Name"), () => definition.Name, value => definition.Name = value);
        DrawTextField(Localization.Get("CategoryEdit.Description"), () => definition.Description, value => definition.Description = value);

        var color = definition.Color;
        if (ImGui.ColorEdit4(Localization.Get("Common.Color"), ref color))
        {
            definition.Color = color;
            Commit();
        }

        DrawIntSlider(Localization.Get("Common.Priority"), () => definition.Priority, value => definition.Priority = value, 0, 1000);
        DrawIntSlider(Localization.Get("Common.Order"), () => definition.Order, value => definition.Order = value, 0, 9999);
    }

    private void DrawItemOrdering(UserCategoryDefinition definition)
    {
        if (ImGui.BeginListBox("##sortCriteria", new Vector2(-1, 110)))
        {
            for (var i = 0; i < definition.ItemSortCriteria.Count; i++)
            {
                var criterion = definition.ItemSortCriteria[i];
                var fieldIndex = (int)criterion.Field;
                var directionIndex = (int)criterion.Direction;

                ImGui.PushID($"criterion{i}");
                if (ImGui.Combo("##field", ref fieldIndex, SortFieldNames, SortFieldNames.Length))
                {
                    criterion.Field = (ItemSortField)fieldIndex;
                    definition.ItemSortCriteria[i] = criterion;
                    Commit();
                }
                ImGui.SameLine();
                if (criterion.Field != ItemSortField.UseGlobal &&
                    ImGui.Combo("##direction", ref directionIndex, SortDirectionNames, SortDirectionNames.Length))
                {
                    criterion.Direction = (SortDirection)directionIndex;
                    definition.ItemSortCriteria[i] = criterion;
                    Commit();
                }
                if (ImGui.ArrowButton("##up", ImGuiDir.Up) && i > 0)
                {
                    (definition.ItemSortCriteria[i - 1], definition.ItemSortCriteria[i]) =
                        (definition.ItemSortCriteria[i], definition.ItemSortCriteria[i - 1]);
                    Commit();
                }
                ImGui.SameLine();
                if (ImGui.ArrowButton("##down", ImGuiDir.Down) && i < definition.ItemSortCriteria.Count - 1)
                {
                    (definition.ItemSortCriteria[i + 1], definition.ItemSortCriteria[i]) =
                        (definition.ItemSortCriteria[i], definition.ItemSortCriteria[i + 1]);
                    Commit();
                }
                ImGui.SameLine();
                if (ImGui.Button("x"))
                {
                    definition.ItemSortCriteria.RemoveAt(i);
                    Commit();
                    ImGui.PopID();
                    break;
                }
                ImGui.PopID();
            }
            ImGui.EndListBox();
        }

        if (ImGui.Combo("##newSortField", ref _addSortField, SortFieldNames, SortFieldNames.Length))
        {
        }
        ImGui.SameLine();
        ImGui.Combo("##newSortDirection", ref _addSortDirection, SortDirectionNames, SortDirectionNames.Length);
        ImGui.SameLine();
        if (ImGuiControls.Button("##addSort", Localization.Get("ItemSort.Add"), FontAwesomeIcon.Plus))
        {
            var field = (ItemSortField)_addSortField;
            if (definition.ItemSortCriteria.All(c => c.Field != field))
            {
                definition.ItemSortCriteria.Add(new ItemSortCriterion
                {
                    Field = field,
                    Direction = (SortDirection)_addSortDirection,
                });
                Commit();
            }
        }

        ImGui.Spacing();
        DrawUintList(Localization.Get("ItemSort.CustomOrder"), definition.CustomItemOrder,
            CategoryDefinitionConfigurationNode.ResolveItemName);
    }

    private void DrawRangeFilters(UserCategoryDefinition definition)
    {
        DrawRangeRow(Localization.Get("RangeFilters.Level"), definition.Rules.Level, 0, 200);
        DrawRangeRow(Localization.Get("RangeFilters.ItemLevel"), definition.Rules.ItemLevel, 0, 2000);
        DrawRangeRowUint(Localization.Get("RangeFilters.VendorPrice"), definition.Rules.VendorPrice, 0, 9_999_999);
    }

    private void DrawStateFilters(UserCategoryDefinition definition)
    {
        DrawStateRow(Localization.Get("StateFilters.Untradable"), definition.Rules.Untradable);
        DrawStateRow(Localization.Get("StateFilters.Unique"), definition.Rules.Unique);
        DrawStateRow(Localization.Get("StateFilters.Collectable"), definition.Rules.Collectable);
        DrawStateRow(Localization.Get("StateFilters.Dyeable"), definition.Rules.Dyeable);
        DrawStateRow(Localization.Get("StateFilters.Repairable"), definition.Rules.Repairable);
        DrawStateRow(Localization.Get("StateFilters.HighQuality"), definition.Rules.HighQuality);
        DrawStateRow(Localization.Get("StateFilters.Desynthesizable"), definition.Rules.Desynthesizable);
        DrawStateRow(Localization.Get("StateFilters.Glamourable"), definition.Rules.Glamourable);
        DrawStateRow(Localization.Get("StateFilters.Spiritbonded"), definition.Rules.FullySpiritbonded);
    }

    private void DrawListFilters(UserCategoryDefinition definition)
    {
        DrawUintList(Localization.Get("ListFilters.AllowedItemIds"), definition.Rules.AllowedItemIds,
            CategoryDefinitionConfigurationNode.ResolveItemName);

        ImGui.Spacing();
        ImGui.TextUnformatted(Localization.Get("ListFilters.NamePatterns"));
        ImGui.Indent();
        for (var i = 0; i < definition.Rules.AllowedItemNamePatterns.Count; i++)
        {
            ImGui.PushID($"pattern{i}");
            var value = definition.Rules.AllowedItemNamePatterns[i];
            ImGui.SetNextItemWidth(-30);
            ImGui.InputText("##value", ref value, 256);
            if (ImGui.IsItemDeactivatedAfterEdit() && value != definition.Rules.AllowedItemNamePatterns[i])
            {
                definition.Rules.AllowedItemNamePatterns[i] = value;
                Commit();
            }
            ImGui.SameLine();
            if (ImGui.Button("x"))
            {
                definition.Rules.AllowedItemNamePatterns.RemoveAt(i);
                Commit();
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }
        ImGui.SetNextItemWidth(-80);
        ImGui.InputTextWithHint("##newPattern", Localization.Get("ListEditor.AddNew"), ref _newPattern, 256);
        ImGui.SameLine();
        if (ImGui.Button("+") && !string.IsNullOrWhiteSpace(_newPattern))
        {
            definition.Rules.AllowedItemNamePatterns.Add(_newPattern);
            _newPattern = string.Empty;
            Commit();
        }
        ImGui.Unindent();

        ImGui.Spacing();
        DrawUintList(Localization.Get("ListFilters.UICategories"), definition.Rules.AllowedUiCategoryIds,
            CategoryDefinitionConfigurationNode.ResolveUiCategoryName);

        ImGui.Spacing();
        ImGui.TextUnformatted(Localization.Get("ListFilters.AllowedRarities"));
        ImGui.Indent();
        for (var i = 0; i < definition.Rules.AllowedRarities.Count; i++)
        {
            ImGui.PushID($"rarity{i}");
            var value = definition.Rules.AllowedRarities[i];
            ImGui.SetNextItemWidth(-30);
            if (ImGui.InputInt("##value", ref value) && value != definition.Rules.AllowedRarities[i])
            {
                definition.Rules.AllowedRarities[i] = value;
                Commit();
            }
            ImGui.SameLine();
            if (ImGui.Button("x"))
            {
                definition.Rules.AllowedRarities.RemoveAt(i);
                Commit();
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }
        ImGui.SetNextItemWidth(-80);
        ImGui.InputInt("##newRarity", ref _newRarity);
        ImGui.SameLine();
        if (ImGui.Button("+") && !definition.Rules.AllowedRarities.Contains(_newRarity))
        {
            definition.Rules.AllowedRarities.Add(_newRarity);
            Commit();
        }
        ImGui.Unindent();
    }

    private void DrawUintList(string label, List<uint> list, Func<uint, string>? resolver = null)
    {
        ImGui.PushID(label);
        ImGui.TextUnformatted(label);
        ImGui.Indent();
        for (var i = 0; i < list.Count; i++)
        {
            ImGui.PushID($"{label}{i}");
            var value = (int)list[i];
            ImGui.SetNextItemWidth(-30);
            if (ImGui.InputInt("##value", ref value) && value != list[i])
            {
                list[i] = (uint)Math.Max(0, value);
                Commit();
            }
            if (resolver is not null && value > 0)
                ImGui.TextWrapped($"  {resolver((uint)Math.Max(0, value))}");
            ImGui.SameLine();
            if (ImGui.Button("x"))
            {
                list.RemoveAt(i);
                Commit();
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }
        ImGui.SetNextItemWidth(-80);
        ImGui.InputInt("##newValue", ref _newUintValue);
        ImGui.SameLine();
        if (ImGui.Button("+") && _newUintValue > 0 && !list.Contains((uint)_newUintValue))
        {
            list.Add((uint)_newUintValue);
            _newUintValue = 0;
            Commit();
        }
        ImGui.Unindent();
        ImGui.PopID();
    }

    private void DrawRangeRow(string label, RangeFilter<int> filter, int min, int max)
    {
        ImGui.PushID(label);
        var enabled = filter.Enabled;
        if (ImGui.Checkbox(label, ref enabled))
        {
            filter.Enabled = enabled;
            Commit();
        }
        if (filter.Enabled)
        {
            var low = filter.Min;
            var high = filter.Max;
            ImGui.SetNextItemWidth(100);
            if (ImGui.InputInt(Localization.Get("Common.Min"), ref low) && low != filter.Min)
            {
                filter.Min = Math.Clamp(low, min, max);
                Commit();
            }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.InputInt(Localization.Get("Common.Max"), ref high) && high != filter.Max)
            {
                filter.Max = Math.Clamp(high, min, max);
                Commit();
            }
        }
        ImGui.PopID();
    }

    private void DrawRangeRowUint(string label, RangeFilter<uint> filter, uint min, uint max)
    {
        ImGui.PushID(label);
        var enabled = filter.Enabled;
        if (ImGui.Checkbox(label, ref enabled))
        {
            filter.Enabled = enabled;
            Commit();
        }
        if (filter.Enabled)
        {
            var low = (int)filter.Min;
            var high = (int)filter.Max;
            ImGui.SetNextItemWidth(100);
            if (ImGui.InputInt(Localization.Get("Common.Min"), ref low) && low != filter.Min)
            {
                filter.Min = (uint)Math.Clamp(low, (int)min, (int)max);
                Commit();
            }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.InputInt(Localization.Get("Common.Max"), ref high) && high != filter.Max)
            {
                filter.Max = (uint)Math.Clamp(high, (int)min, (int)max);
                Commit();
            }
        }
        ImGui.PopID();
    }

    private void DrawStateRow(string label, StateFilter filter)
    {
        ImGui.PushID(label);
        var index = Math.Clamp(filter.State, 0, 2);
        if (ImGui.Combo(label, ref index, ToggleNames, ToggleNames.Length))
        {
            filter.State = index;
            Commit();
        }
        ImGui.PopID();
    }

    private static void DrawTextField(string label, Func<string> get, Action<string> set)
    {
        var value = get();
        ImGui.InputText(label, ref value, 256);
        if (ImGui.IsItemDeactivatedAfterEdit() && value != get())
        {
            set(value);
            Commit();
        }
    }

    private static void DrawIntSlider(string label, Func<int> get, Action<int> set, int min, int max)
    {
        var value = get();
        if (ImGui.SliderInt(label, ref value, min, max))
        {
            set(value);
            Commit();
        }
    }

    private static void Commit()
    {
        Util.SaveConfig(System.Config);
        InventoryOrchestrator.RefreshAll(updateMaps: true);
    }

    private void AddCategory()
    {
        var newCategory = new UserCategoryDefinition
        {
            Name = Localization.F("CategoryConfig.NewCategory", System.Config.Categories.UserCategories.Count + 1),
            Order = System.Config.Categories.UserCategories.Count,
        };

        System.Config.Categories.UserCategories.Add(newCategory);
        Util.SaveConfig(System.Config);
        InventoryOrchestrator.RefreshAll(updateMaps: true);

        Refresh();
        _selected = _wrappers.FirstOrDefault(w =>
            w.Kind == CategoryWrapperKind.User &&
            ReferenceEquals(w.CategoryDefinition, newCategory));
    }

    private void RemoveCategory()
    {
        if (_selected is null || _selected.CategoryDefinition is null)
            return;

        if (_selected.Kind is not (CategoryWrapperKind.User or CategoryWrapperKind.Override))
            return;

        var definition = _selected.CategoryDefinition;
        if (CategoryOverrideKey.TryParseGameCategory(definition.OverrideSourceKey, out var gameId))
            System.Config.Categories.DisabledGameCategoryIds.Remove(gameId);

        System.Config.Categories.UserCategories.Remove(definition);
        Util.SaveConfig(System.Config);
        InventoryOrchestrator.RefreshAll(updateMaps: true);

        _selected = null;
        Refresh();
    }

    private static void ApplyImported(UserCategoryDefinition target, UserCategoryDefinition imported)
    {
        target.Name = imported.Name;
        target.Description = imported.Description;
        target.Order = imported.Order;
        target.Priority = imported.Priority;
        target.Color = imported.Color;
        target.Enabled = imported.Enabled;
        target.Pinned = imported.Pinned;
        target.ItemSortCriteria = CategorySettings.NormalizeItemSortCriteria(imported.ItemSortCriteria, true);
        target.CustomItemOrder = imported.CustomItemOrder;
        target.Rules = imported.Rules;
    }

    private static List<CategoryWrapper> CreateCategoryWrappers()
    {
        var wrappers = new List<CategoryWrapper>
        {
            CategoryWrapper.ForGeneralSettings(),
        };

        foreach (var def in System.Config.Categories.UserCategories)
            wrappers.Add(CategoryWrapper.ForUserOrOverride(def));

        var overriddenByBuiltIn = new HashSet<uint>();
        foreach (var source in ExternalCategoryManager.RegisteredSources)
        {
            if (!source.IsBuiltIn) continue;
            foreach (var id in source.OverriddenGameCategoryIds)
                overriddenByBuiltIn.Add(id);
        }

        foreach (var source in ExternalCategoryManager.RegisteredSources)
        {
            if (source.IsBuiltIn && !System.Config.Categories.ShowBuiltInSourcesInConfig) continue;
            if (!source.IsBuiltIn && !System.Config.Categories.ShowExternalSourcesInConfig) continue;
            wrappers.Add(CategoryWrapper.ForExternalSource(source));
        }

        if (System.Config.Categories.ShowGameCategoriesInConfig)
        {
            var disabledGameIds = System.Config.Categories.DisabledGameCategoryIds;
            var sheet = Services.DataManager.GetExcelSheet<ItemUICategory>();
            foreach (var row in sheet)
            {
                if (row.RowId == 0) continue;
                if (disabledGameIds.Contains(row.RowId)) continue;
                if (overriddenByBuiltIn.Contains(row.RowId)) continue;
                var name = row.Name.ToString();
                if (string.IsNullOrWhiteSpace(name)) continue;
                wrappers.Add(CategoryWrapper.ForGameCategory(row.RowId));
            }
        }

        return wrappers;
    }

    private static string[] BuildEnumNames<T>() where T : struct, Enum =>
        Enum.GetValues<T>().Select(value =>
            value.GetType().GetField(value.ToString())?
                .GetCustomAttributes(typeof(DescriptionAttribute), false)
                .OfType<DescriptionAttribute>()
                .FirstOrDefault()?.Description ?? value.ToString()).ToArray();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _windowSystem.RemoveWindow(this);
        GC.SuppressFinalize(this);
    }
}
