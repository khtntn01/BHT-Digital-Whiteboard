using BHT.Core.Models;

namespace BHT.Settings;

public sealed class PenPreset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Bút viết";
    public PenType PenType { get; set; } = PenType.Regular;
    public string ColorHex { get; set; } = "#FF1A1F36";
    public double Thickness { get; set; } = 3.5;
    public double Opacity { get; set; } = 1.0;
    public bool UsePressure { get; set; } = true;
    public bool UseTilt { get; set; } = true;
}

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Light;
    public int AutoSaveIntervalSeconds { get; set; } = 20;
    public bool PalmRejectionEnabled { get; set; } = true;
    public bool TouchDrawingEnabled { get; set; } = true;
    public double EraserRadius { get; set; } = 16.0;

    // AI Handwriting Beautifier defaults
    public bool AutoBeautifyEnabled { get; set; } = false;
    public int AutoBeautifyIdleMs { get; set; } = 1400;
    public BeautifyMode DefaultBeautifyMode { get; set; } = BeautifyMode.HandwritingToText;
    public double DefaultBeautifyIntensity { get; set; } = 0.85;
    public string DefaultTypedFontFamily { get; set; } = "Segoe UI";
    public double DefaultTypedFontSize { get; set; } = 26.0;

    // Layout visibility
    public bool ShowLeftToolbar { get; set; } = true;
    public bool ShowRightPanel { get; set; } = true;
    public bool ShowBottomBar { get; set; } = true;

    public List<string> CustomColorPalette { get; set; } = new()
    {
        "#FF111827", "#FF1E40AF", "#FFDC2626", "#FF059669",
        "#FFD97706", "#FF7C3AED", "#FFDB2777", "#FF0891B2",
        "#FFFFFFFF", "#FFFDE047", "#FF86EFAC", "#FF93C5FD",
        "#FFFCA5A5", "#FFC4B5FD", "#FFFDBA74", "#FF64748B"
    };

    public List<PenPreset> FavoritePens { get; set; } = new()
    {
        new PenPreset { Name = "Bút thường đen", PenType = PenType.Regular, ColorHex = "#FF111827", Thickness = 3.2, Opacity = 1.0 },
        new PenPreset { Name = "Bút mực xanh", PenType = PenType.Fountain, ColorHex = "#FF1D4ED8", Thickness = 3.6, Opacity = 1.0 },
        new PenPreset { Name = "Bút thường đỏ", PenType = PenType.Regular, ColorHex = "#FFDC2626", Thickness = 3.8, Opacity = 1.0 },
        new PenPreset { Name = "Bút mực xanh lá", PenType = PenType.Fountain, ColorHex = "#FF059669", Thickness = 3.5, Opacity = 1.0 },
        new PenPreset { Name = "Dạ quang vàng", PenType = PenType.Highlighter, ColorHex = "#FFFACC15", Thickness = 18.0, Opacity = 0.42, UsePressure = false },
        new PenPreset { Name = "Dạ quang hồng", PenType = PenType.Highlighter, ColorHex = "#FFF472B6", Thickness = 18.0, Opacity = 0.42, UsePressure = false }
    };

    public List<string> RecentFiles { get; set; } = new();
    public List<string> StudentRoster { get; set; } = new()
    {
        "Nguyễn Minh Anh", "Trần Gia Bảo", "Lê Hoàng Châu", "Phạm Đức Dũng",
        "Hoàng Khánh Hà", "Vũ Tuấn Kiệt", "Đặng Ngọc Linh", "Bùi Quang Minh",
        "Đỗ Thảo Nhi", "Ngô Hải Phong", "Dương Quỳnh Trang", "Lý Gia Huy"
    };
}
