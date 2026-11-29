using System;
using Dalamud.Interface;
using Dalamud.Plugin;
using RebornMaterial;

namespace Mappy.Classes;

/// <summary>
/// Material Design 3 theming for MappyEx. Pushing the M3 style around every
/// window frame recolors all native ImGui widgets (config tabs, marker editors,
/// list windows) without rewriting each control.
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
            Service.Log.Error(ex, "[M3Theme] Failed to initialize; falling back to default ImGui style");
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
            Service.Log.Error(ex, "[M3Theme] Per-frame update failed; M3 disabled until reload");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pluginInterface.UiBuilder.Draw -= BeginFrame;
        try { M3.Dispose(); } catch (Exception ex) { Service.Log.Error(ex, "[M3Theme] Dispose failed"); }
    }

    private sealed class EmptyScope : IDisposable
    {
        public static readonly EmptyScope Instance = new();
        public void Dispose() { }
    }
}
