using System;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RebornMaterial;

namespace PilgrimsTraverse.UI;

/// <summary>
/// Material Design 3 theming for PilgrimsTraverse. M3Style.Push recolors every
/// native ImGui widget (buttons, checkboxes, sliders, combos, tables) in one go,
/// so the existing FSD UI gains MD3 styling without rewriting each control.
/// </summary>
internal sealed class M3Theme : IDisposable
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly IPluginLog _log;
    private bool _frameFailed;
    private bool _disposed;

    public M3Theme(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _log = log;

        try
        {
            M3.ElementBaseline = 0.9f;
            M3.Initialize(pluginInterface, new M3Settings());
            pluginInterface.UiBuilder.Draw += BeginFrame;
        }
        catch (Exception ex)
        {
            _log.Error(ex, "[M3Theme] Failed to initialize; falling back to default ImGui style");
            try { M3.Dispose(); } catch { /* ignore */ }
        }
    }

    public static bool IsAvailable => M3.IsInitialized;

    /// <summary>Pushes the MD3 colour scheme and metrics; dispose when the frame is done.</summary>
    public static M3Style.Scope Push() => IsAvailable ? M3Style.Push(M3Density.Compact) : default;

    private void BeginFrame()
    {
        if (_frameFailed) return;
        try { M3.BeginFrame(); }
        catch (Exception ex)
        {
            _frameFailed = true;
            _log.Error(ex, "[M3Theme] Per-frame update failed; M3 disabled until reload");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pluginInterface.UiBuilder.Draw -= BeginFrame;
        try { M3.Dispose(); } catch (Exception ex) { _log.Error(ex, "[M3Theme] Dispose failed"); }
    }
}
