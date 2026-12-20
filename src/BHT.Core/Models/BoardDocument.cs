namespace BHT.Core.Models;

public sealed class BoardPage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Trang 1";
    public BoardBackgroundStyle BackgroundStyle { get; set; } = BoardBackgroundStyle.LinedPaper;
    public string CustomBackgroundColorHex { get; set; } = "#FFFFFFFF";
    public string? CustomBackgroundImagePath { get; set; }
    public double GridSpacing { get; set; } = 32;
    public double ViewportPanX { get; set; }
    public double ViewportPanY { get; set; }
    public double ViewportZoom { get; set; } = 1.0;
    public List<StrokeData> Strokes { get; set; } = new();
    public List<BoardElement> Elements { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAtUtc { get; set; } = DateTime.UtcNow;

    public BoardPage Clone(string? newTitle = null)
    {
        return new BoardPage
        {
            Id = Guid.NewGuid(),
            Title = newTitle ?? $"{Title} (Bản sao)",
            BackgroundStyle = BackgroundStyle,
            CustomBackgroundColorHex = CustomBackgroundColorHex,
            CustomBackgroundImagePath = CustomBackgroundImagePath,
            GridSpacing = GridSpacing,
            ViewportPanX = ViewportPanX,
            ViewportPanY = ViewportPanY,
            ViewportZoom = ViewportZoom,
            Strokes = Strokes.Select(s => s.Clone(newId: true)).ToList(),
            Elements = Elements.Select(e => e.Clone(newId: true)).ToList(),
            CreatedAtUtc = DateTime.UtcNow,
            ModifiedAtUtc = DateTime.UtcNow
        };
    }
}

public sealed class BoardDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Bảng giảng dạy mới";
    public string Subject { get; set; } = "Toán học THCS";
    public string Author { get; set; } = "Giáo viên";
    public string SchemaVersion { get; set; } = "1.0.0";
    public int ActivePageIndex { get; set; }
    public List<BoardPage> Pages { get; set; } = new() { new BoardPage() };
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAtUtc { get; set; } = DateTime.UtcNow;

    public BoardPage ActivePage
    {
        get
        {
            if (Pages.Count == 0) Pages.Add(new BoardPage());
            if (ActivePageIndex < 0 || ActivePageIndex >= Pages.Count) ActivePageIndex = 0;
            return Pages[ActivePageIndex];
        }
    }
}
