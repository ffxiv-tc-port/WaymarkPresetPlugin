using System;
using System.Numerics;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace WaymarkPresetPlugin.Windows.Config;

public partial class ConfigWindow : Window, IDisposable
{
    private readonly Plugin Plugin;

    public ConfigWindow(Plugin plugin) : base("Configuration##WaymarkPresetPlugin")
    {
        Plugin = plugin;

        InitHelp();
    }

    public void Dispose()
    {
        CoordinateSystemsDiagram?.Dispose();
    }

    public override void PreDraw()
    {
        base.PreDraw();
        // Window 套用時會再乘 GlobalScale；字級要在繪製期間才讀得到，所以在這裡算。
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = UiScale.WindowPx(450, 540),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };
    }

    public override void Draw()
    {
        using var tabBar = ImRaii.TabBar("##ConfigTabBar");
        if (!tabBar.Success)
            return;

        Settings();

        Help();

        About();
    }
}
