using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using RebornMaterial;

namespace AetherBags.ImGuiUi;

/// <summary>
/// Window base that renders an M3 shell: no native title bar/background,
/// M3 backdrop, compact density theme and a themed title strip with close button.
/// </summary>
public abstract class M3Window : Window
{
    private M3Style.Scope _theme;

    protected M3Window(string name) : base(name,
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse)
    {
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    protected abstract string Title { get; }

    public override void PreDraw()
    {
        _theme = M3.IsInitialized ? M3Style.Push(M3UiService.CurrentDensity) : default;
        base.PreDraw();
    }

    public override void PostDraw()
    {
        base.PostDraw();
        _theme.Dispose();
        _theme = default;
    }

    protected void DrawShell()
    {
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 12 * M3.Scale);
        ImGui.TextUnformatted(Title);
        ImGui.SameLine(ImGui.GetWindowWidth() - 34 * M3.Scale);
        if (ImGuiControls.Button("##close", string.Empty, Dalamud.Interface.FontAwesomeIcon.Times,
                M3ButtonStyle.Text, 24 * M3.Scale))
            IsOpen = false;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 12 * M3.Scale);
        ImGui.Separator();
    }
}
