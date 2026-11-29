using System;
using Dalamud.Plugin;
using RebornMaterial;
using Logger = Umbra.Common.Logger;

namespace Umbra.Windows;

/// <summary>
/// Material Design 3 theming for UmbraEx's ImGui-based surfaces (popups, drop-downs,
/// third-party plugin config windows). Umbra's own window content is drawn by
/// Una.Drawing nodes with its own UDT theme, so those are intentionally untouched.
/// </summary>
public sealed class M3Theme : IDisposable
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private bool _frameFailed;
    private bool _disposed;

    public M3Theme(IDalamudPluginInterface pluginInterface)
    {
        _pluginInterface = pluginInterface;

        try
        {
            M3.ElementBaseline = 0.9f;
            M3.Initialize(pluginInterface, new M3Settings());
            pluginInterface.UiBuilder.Draw += BeginFrame;
        }
        catch (Exception ex)
        {
            Logger.Error($"[M3Theme] Failed to initialize: {ex.Message}");
            try { M3.Dispose(); } catch { /* ignore */ }
        }
    }

    public static bool IsAvailable => M3.IsInitialized;

    public static IDisposable Push() => IsAvailable ? M3Style.Push(M3Density.Compact) : EmptyScope.Instance;

    private void BeginFrame()
    {
        if (_frameFailed) return;
        try { M3.BeginFrame(); }
        catch (Exception ex)
        {
            _frameFailed = true;
            Logger.Error($"[M3Theme] Per-frame update failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pluginInterface.UiBuilder.Draw -= BeginFrame;
        try { M3.Dispose(); } catch (Exception ex) { Logger.Error($"[M3Theme] Dispose failed: {ex.Message}"); }
    }

    private sealed class EmptyScope : IDisposable
    {
        public static readonly EmptyScope Instance = new();
        public void Dispose() { }
    }
}
