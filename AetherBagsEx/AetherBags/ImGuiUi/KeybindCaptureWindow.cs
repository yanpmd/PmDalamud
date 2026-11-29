using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AetherBags.Configuration;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Windowing;

namespace AetherBags.ImGuiUi;

/// <summary>
/// ImGui replacement for KeybindConfigAddon. Captures a key combination on the
/// next key press, then reports it through <see cref="OnKeybindChanged"/>.
/// </summary>
public sealed class KeybindCaptureWindow : M3Window, IDisposable
{
    private readonly WindowSystem _windowSystem;
    private readonly HashSet<VirtualKey> _modifiers = [];
    private VirtualKey _key = VirtualKey.NO_KEY;
    private bool _disposed;

    public Action<Keybind>? OnKeybindChanged { get; set; }

    protected override string Title => Localization.Get("Keybind.SetKeybind");

    public KeybindCaptureWindow(WindowSystem windowSystem)
        : base("AetherBagsEx Keybind Capture###AetherBagsExKeybindCapture")
    {
        _windowSystem = windowSystem;
        _windowSystem.AddWindow(this);
        Size = new Vector2(360, 130);
        IsOpen = false;
    }

    public void Open(Keybind initial)
    {
        _key = initial.Key;
        _modifiers.Clear();
        foreach (var modifier in initial.Modifiers)
            _modifiers.Add(modifier);
        IsOpen = true;
        BringToFront();
    }

    public override void Draw()
    {
        DrawShell();
        ImGui.TextWrapped(Localization.Get("Keybind.PressCombo"));

        ImGui.Separator();

        var current = FormatCombo();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputText("##currentCombo", ref current, 128, ImGuiInputTextFlags.ReadOnly);

        CapturePressedKeys();

        ImGui.Separator();

        if (ImGuiControls.Button("##confirmKeybind", Localization.Get("Common.Confirm"), FontAwesomeIcon.Check) && _key != VirtualKey.NO_KEY)
        {
            OnKeybindChanged?.Invoke(new Keybind
            {
                Key = _key,
                Modifiers = new HashSet<VirtualKey>(_modifiers),
            });
            IsOpen = false;
        }

        ImGui.SameLine();

        if (ImGuiControls.Button("##cancelKeybind", Localization.Get("Common.Cancel"), FontAwesomeIcon.Times, RebornMaterial.M3ButtonStyle.Text))
            IsOpen = false;
    }

    private void CapturePressedKeys()
    {
        // Modifiers reflect what is physically held right now; the main key stays
        // latched until another bindable key is pressed or confirm/cancel is used.
        _modifiers.Clear();
        foreach (var key in Enum.GetValues<VirtualKey>())
        {
            if (!key.IsModifier() || !Services.KeyState.IsVirtualKeyValid(key) || !Services.KeyState[key])
                continue;
            _modifiers.Add(key);
        }

        foreach (var key in Enum.GetValues<VirtualKey>())
        {
            if (!key.IsKey() || !Services.KeyState.IsVirtualKeyValid(key) || !Services.KeyState[key])
                continue;
            _key = key;
            break;
        }

        if (Services.KeyState[VirtualKey.ESCAPE])
            IsOpen = false;
    }

    private string FormatCombo()
    {
        if (_key == VirtualKey.NO_KEY)
            return Localization.Get("Keybind.NoConflicts");

        return string.Join(" + ", _modifiers.OrderByModifier().Append(_key).Select(key => key.GetDisplayName()));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _windowSystem.RemoveWindow(this);
        GC.SuppressFinalize(this);
    }
}
