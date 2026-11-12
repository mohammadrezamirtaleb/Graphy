using System.Windows;
using System.Windows.Media;

namespace Pf.App.Views;

/// <summary>Applies Graphy's user-selected gray/orange palette to desktop surfaces.</summary>
internal static class StudioTheme
{
    internal static bool IsDark { get; private set; } = true;

    internal static void SetMode(bool dark)
    {
        IsDark = dark;
        if (Application.Current == null) return;
        foreach (Window window in Application.Current.Windows) Apply(window.Resources, dark);
    }

    internal static void Apply(ResourceDictionary resources, bool dark)
    {
        string[] keys = ["StudioBase", "StudioPanel", "StudioRaised", "StudioBorder", "StudioText",
            "StudioMuted", "StudioAccent", "StudioAccentInk", "StudioSelection", "StudioFocus", "StudioThumb", "StudioAccentText", "StudioMenuFill", "StudioMenuEdge"];
        string[] colors = dark
            ? ["#495057", "#41484F", "#596169", "#747C84", "#F8F9FA", "#DEE2E6", "#FB8500", "#212529", "#6B543C", "#655440", "#ADB5BD", "#FFB45C", "#30363D", "#828E9A"]
            : ["#F8F9FA", "#FFFFFF", "#E9ECEF", "#CED4DA", "#212529", "#495057", "#FB8500", "#212529", "#FFE0B2", "#FFF0DB", "#868E96", "#A64B00", "#F1F4F7", "#A3AFBA"];
        for (int i = 0; i < keys.Length; i++)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
            brush.Freeze();
            resources[keys[i]] = brush;
        }
        resources[SystemColors.ControlBrushKey] = resources["StudioRaised"];
        resources[SystemColors.ControlLightBrushKey] = resources["StudioRaised"];
        resources[SystemColors.ControlDarkBrushKey] = resources["StudioBorder"];
        resources[SystemColors.ControlTextBrushKey] = resources["StudioText"];
        resources[SystemColors.WindowBrushKey] = resources["StudioPanel"];
        resources[SystemColors.WindowTextBrushKey] = resources["StudioText"];
        resources[SystemColors.HighlightBrushKey] = resources["StudioSelection"];
        resources[SystemColors.HighlightTextBrushKey] = resources["StudioText"];
    }
}
