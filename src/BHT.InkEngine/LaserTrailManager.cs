using System.Windows.Media;
using BHT.Core.Models;

namespace BHT.InkEngine;

public sealed class LaserTrail
{
    public List<InkPoint> Points { get; } = new();
    public string ColorHex { get; init; } = "#FFEF4444";
    public double Thickness { get; init; } = 6.0;
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class LaserTrailManager
{
    private readonly List<LaserTrail> _trails = new();
    private LaserTrail? _activeTrail;
    public double FadeDurationMs { get; set; } = 1600.0;

    public bool HasActiveTrails => _trails.Count > 0;

    public void BeginTrail(InkPoint start, string colorHex, double thickness)
    {
        _activeTrail = new LaserTrail
        {
            ColorHex = colorHex,
            Thickness = thickness,
            LastUpdatedUtc = DateTime.UtcNow
        };
        _activeTrail.Points.Add(start);
        _trails.Add(_activeTrail);
    }

    public void AddPoint(InkPoint pt)
    {
        if (_activeTrail == null) return;
        if (_activeTrail.Points.Count == 0 || _activeTrail.Points[^1].DistanceTo(pt) >= 1.5)
        {
            _activeTrail.Points.Add(pt);
            _activeTrail.LastUpdatedUtc = DateTime.UtcNow;
        }
    }

    public void EndTrail()
    {
        _activeTrail = null;
    }

    public bool PruneExpired()
    {
        var now = DateTime.UtcNow;
        int removed = _trails.RemoveAll(t => (now - t.LastUpdatedUtc).TotalMilliseconds > FadeDurationMs && t != _activeTrail);
        return removed > 0 || _trails.Count > 0;
    }

    public void Render(DrawingContext dc)
    {
        var now = DateTime.UtcNow;
        foreach (var trail in _trails)
        {
            double ageMs = (now - trail.LastUpdatedUtc).TotalMilliseconds;
            double alpha = trail == _activeTrail
                ? 1.0
                : Math.Clamp(1.0 - (ageMs / FadeDurationMs), 0.0, 1.0);
            if (alpha <= 0.01 || trail.Points.Count == 0) continue;

            StrokeGeometryBuilder.DrawLaserStroke(dc, trail.Points, trail.ColorHex, trail.Thickness, alpha);
        }
    }
}
