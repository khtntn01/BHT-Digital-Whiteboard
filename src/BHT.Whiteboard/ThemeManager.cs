using System.Windows;
using System.Windows.Media;
using BHT.Core.Models;

namespace BHT.Whiteboard;

public static class ThemeManager
{
    public static void ApplyTheme(AppTheme theme)
    {
        var res = Application.Current.Resources;
        switch (theme)
        {
            case AppTheme.Dark:
                SetColor(res, "ChromeBgBrush", "#FF111827");
                SetColor(res, "PanelBgBrush", "#FF1F2937");
                SetColor(res, "SurfaceBgBrush", "#FF273244");
                SetColor(res, "BorderBrushSoft", "#FF374151");
                SetColor(res, "TextPrimaryBrush", "#FFF9FAFB");
                SetColor(res, "TextSecondaryBrush", "#FF9CA3AF");
                SetColor(res, "AccentBrush", "#FF3B82F6");
                SetColor(res, "AccentSoftBrush", "#FF1E3A8A");
                break;

            case AppTheme.Presentation:
                SetColor(res, "ChromeBgBrush", "#FF0F172A");
                SetColor(res, "PanelBgBrush", "#FF1E293B");
                SetColor(res, "SurfaceBgBrush", "#FF334155");
                SetColor(res, "BorderBrushSoft", "#FF475569");
                SetColor(res, "TextPrimaryBrush", "#FFF8FAFC");
                SetColor(res, "TextSecondaryBrush", "#FFCBD5E1");
                SetColor(res, "AccentBrush", "#FFF59E0B");
                SetColor(res, "AccentSoftBrush", "#FF78350F");
                break;

            default: // Light
                SetColor(res, "ChromeBgBrush", "#FFF8FAFC");
                SetColor(res, "PanelBgBrush", "#FFFFFFFF");
                SetColor(res, "SurfaceBgBrush", "#FFF1F5F9");
                SetColor(res, "BorderBrushSoft", "#FFE2E8F0");
                SetColor(res, "TextPrimaryBrush", "#FF0F172A");
                SetColor(res, "TextSecondaryBrush", "#FF64748B");
                SetColor(res, "AccentBrush", "#FF2563EB");
                SetColor(res, "AccentSoftBrush", "#FFDBEAFE");
                break;
        }
    }

    private static void SetColor(ResourceDictionary res, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
