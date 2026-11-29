using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using AetherBags.Configuration;
using AetherBags.Helpers;
using AetherBags.Inventory;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using RebornMaterial;

namespace AetherBags.ImGuiUi;

/// <summary>
/// Material Design 3 control wrappers. Each control is rendered inside an
/// M3SettingRow so the label/supporting text is drawn to the left of it,
/// matching BossMod Reborn's settings layout.
/// </summary>
internal static class ImGuiControls
{
    private static float ControlWidth => M3SettingRow.MaxControlWidth();
    private static int _id;
    private static string NextId(string prefix) => $"##{prefix}{++_id}";

    public static void Checkbox(string label, Func<bool> get, Action<bool> set, Action? changed = null)
    {
        var value = get();
        var row = M3SettingRow.Begin(label, null, M3Widgets.SwitchSize());
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.Switch(NextId("switch"), ref value);
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void IndentedCheckbox(string label, Func<bool> get, Action<bool> set, Action? changed = null)
    {
        Checkbox("    " + label, get, set, changed);
    }

    public static void Slider(string label, Func<int> get, Action<int> set, int min, int max, Action? changed = null)
    {
        var value = get();
        var row = M3SettingRow.Begin(label, null, new Vector2(ControlWidth, M3Widgets.ComboHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.SliderInt(NextId("slider"), ref value, min, max, value.ToString(), ControlWidth);
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void InputInt(string label, Func<int> get, Action<int> set, Action? changed = null)
    {
        var value = get();
        var width = M3Widgets.NumberFieldWidth();
        var row = M3SettingRow.Begin(label, null, new Vector2(width, M3Widgets.NumberFieldHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.NumberField(NextId("int"), ref value, width);
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void InputText(string label, Func<string> get, Action<string> set, int max = 256, Action? changed = null)
    {
        var value = get();
        var row = M3SettingRow.Begin(label, null, new Vector2(ControlWidth, M3Widgets.ComboHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.TextField(NextId("text"), string.Empty, ref value, ControlWidth, max);
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void Color(string label, Func<Vector4> get, Action<Vector4> set, Action? changed = null)
    {
        var value = get();
        var size = M3Widgets.ColorSwatchSize;
        var row = M3SettingRow.Begin(label, null, new Vector2(size, size));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.ColorSwatch(NextId("color"), ref value);
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void Combo<T>(string label, Func<T> get, Action<T> set, IReadOnlyList<T> values,
        Func<T, string> name, Action? changed = null) where T : struct, Enum
    {
        var value = get();
        var row = M3SettingRow.Begin(label, null, new Vector2(ControlWidth, M3Widgets.ComboHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.Combo(NextId("combo"), ref value, ControlWidth, item => name(item));
        M3SettingRow.End(row);
        if (hit) { set(value); changed?.Invoke(); }
    }

    public static void EnumCombo<T>(string label, Func<T> get, Action<T> set, Action? changed = null) where T : struct, Enum
        => Combo(label, get, set, Enum.GetValues<T>(), EnumName, changed);

    public static string EnumName<T>(T value) where T : struct, Enum
    {
        var field = typeof(T).GetField(value.ToString());
        if (field is not null)
        {
            var attr = field.GetCustomAttributes(typeof(DescriptionAttribute), false)
                .OfType<DescriptionAttribute>().FirstOrDefault();
            if (attr is not null) return attr.Description;
        }
        return value.ToString();
    }

    public static void Combo(string label, Func<string> get, Action<string> set,
        IReadOnlyList<string> values, Action? changed = null)
    {
        var index = 0;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == get()) { index = i; break; }
        }
        var names = values.ToArray();
        var row = M3SettingRow.Begin(label, null, new Vector2(ControlWidth, M3Widgets.ComboHeight));
        ImGui.SetCursorScreenPos(row.ControlPosition);
        var hit = M3Widgets.Combo(NextId("strcombo"), ref index, names, ControlWidth);
        M3SettingRow.End(row);
        if (hit) { set(values[index]); changed?.Invoke(); }
    }

    public static bool Button(string id, string label, FontAwesomeIcon icon = (FontAwesomeIcon)0,
        M3ButtonStyle style = M3ButtonStyle.Tonal, float? width = null) =>
        M3Widgets.Button(id, label, style, icon, width);

    public static void SaveAndRefresh()
    {
        Util.SaveConfig(System.Config);
        InventoryOrchestrator.RefreshAll(updateMaps: true);
    }

    public static void Save()
    {
        Util.SaveConfig(System.Config);
    }
}
