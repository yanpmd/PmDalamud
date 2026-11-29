using System;
using System.Numerics;
using AetherBags.Configuration;
using AetherBags.Helpers;
using Dalamud.Plugin;
using RebornMaterial;

namespace AetherBags.ImGuiUi;

/// <summary>
/// Material Design 3 (RebornMaterial) lifecycle for the plugin.
/// Mirrors BossMod Reborn's MaterialUI: initialize once, drive M3.BeginFrame
/// before any other ImGui window draws, and dispose on unload.
/// </summary>
public sealed class M3UiService : IDisposable
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private bool _frameFailed;
    private bool _disposed;

    public M3UiService(IDalamudPluginInterface pluginInterface)
    {
        _pluginInterface = pluginInterface;

        try
        {
            M3.ElementBaseline = 0.9f;
            M3.Initialize(pluginInterface, new ConfigBridge());
            pluginInterface.UiBuilder.Draw += BeginFrame;
        }
        catch (Exception ex)
        {
            Services.Logger.Error(ex, "[M3Ui] Failed to initialize, falling back to plain ImGui");
            try { M3.Dispose(); } catch { /* ignore */ }
        }
    }

    /// <summary>Density for the current settings: compact when the user enabled it.</summary>
    public static M3Density CurrentDensity =>
        System.Config?.General?.M3CompactLayout == true ? M3Density.Tight : M3Density.Compact;

    private void BeginFrame()
    {
        if (_frameFailed) return;
        try
        {
            M3.BeginFrame();
        }
        catch (Exception ex)
        {
            _frameFailed = true;
            Services.Logger.Error(ex, "[M3Ui] Per-frame update failed; M3 disabled until reload");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pluginInterface.UiBuilder.Draw -= BeginFrame;
        try { M3.Dispose(); } catch (Exception ex) { Services.Logger.Error(ex, "[M3Ui] Dispose failed"); }
        GC.SuppressFinalize(this);
    }

    /// <summary>Bridges M3 settings to the plugin config so they persist and update live.</summary>
    private sealed class ConfigBridge : IM3Settings
    {
        private static GeneralSettings General => System.Config.General;

        public Vector4 UiAccentColor
        {
            get => General.M3AccentColor;
            set => General.M3AccentColor = value;
        }

        public float UiTextScale
        {
            get => General.M3TextScale;
            set => General.M3TextScale = value;
        }

        public float UiElementScale
        {
            get => General.M3ElementScale;
            set => General.M3ElementScale = value;
        }

        public float UiPaddingScale
        {
            get => General.M3PaddingScale;
            set => General.M3PaddingScale = value;
        }

        public float UiMotionScale
        {
            get => General.M3MotionScale;
            set => General.M3MotionScale = value;
        }

        public bool UiIconSidebar
        {
            get => General.M3IconSidebar;
            set => General.M3IconSidebar = value;
        }

        public bool UiDescriptionTooltips
        {
            get => !General.M3InlineDescriptions;
            set => General.M3InlineDescriptions = !value;
        }

        public bool UiLightTheme { get; set; }

        public void Persist() => Util.SaveConfig(System.Config);
    }
}
