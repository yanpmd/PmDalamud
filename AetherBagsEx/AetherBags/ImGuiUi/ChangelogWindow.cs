using System;
using System.Numerics;
using AetherBags.Helpers;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AetherBags.ImGuiUi;

public sealed class ChangelogWindow : M3Window, IDisposable
{
    private readonly WindowSystem _windowSystem;
    private bool _disposed;

    protected override string Title => Localization.Get("Window.Changelog");

    public ChangelogWindow(WindowSystem windowSystem)
        : base("AetherBagsEx Changelog###AetherBagsExChangelog")
    {
        _windowSystem = windowSystem;
        _windowSystem.AddWindow(this);
        Size = new Vector2(640, 512);
        IsOpen = false;
    }

    public void ToggleWindow() => IsOpen = !IsOpen;

    public override void Draw()
    {
        DrawShell();
        foreach (var version in ChangelogParser.Load())
        {
            ImGui.TextWrapped(version.Version);
            ImGui.Indent();
            foreach (var item in version.Items)
                ImGui.BulletText(item);
            ImGui.Unindent();
            ImGui.Separator();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _windowSystem.RemoveWindow(this);
        GC.SuppressFinalize(this);
    }
}
