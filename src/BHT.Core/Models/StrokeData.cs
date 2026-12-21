using System.Text.Json.Serialization;

namespace BHT.Core.Models;

public sealed class StrokeData
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public PenType PenType { get; set; } = PenType.Regular;
    public string ColorHex { get; set; } = "#FF1A1F36";
    public double Thickness { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public bool UsePressure { get; set; } = true;
    public bool UseTilt { get; set; } = true;
    public List<InkPoint> Points { get; set; } = new();

    /// <summary>
    /// Preserves raw pre-beautification points so the teacher can revert or adjust intensity at any time.
    /// </summary>
    public List<InkPoint>? OriginalPoints { get; set; }
    public PenType? OriginalPenType { get; set; }
    public double? OriginalThickness { get; set; }
    public bool IsBeautified { get; set; }
    public BeautifyMode? BeautifyModeApplied { get; set; }
    public int RevealOrder { get; set; }
    public Guid? GroupId { get; set; }

    [JsonIgnore]
    public WorldRect Bounds => ComputeBounds();

    public WorldRect ComputeBounds()
    {
        if (Points.Count == 0) return WorldRect.Empty;
        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in Points)
        {
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        double pad = Math.Max(2.0, Thickness);
        return new WorldRect(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
    }

    public StrokeData Clone(bool newId = false)
    {
        return new StrokeData
        {
            Id = newId ? Guid.NewGuid() : Id,
            PenType = PenType,
            ColorHex = ColorHex,
            Thickness = Thickness,
            Opacity = Opacity,
            UsePressure = UsePressure,
            UseTilt = UseTilt,
            Points = new List<InkPoint>(Points),
            OriginalPoints = OriginalPoints != null ? new List<InkPoint>(OriginalPoints) : null,
            OriginalPenType = OriginalPenType,
            OriginalThickness = OriginalThickness,
            IsBeautified = IsBeautified,
            BeautifyModeApplied = BeautifyModeApplied,
            RevealOrder = RevealOrder,
            GroupId = GroupId
        };
    }

    public void Translate(double dx, double dy)
    {
        for (int i = 0; i < Points.Count; i++)
        {
            var p = Points[i];
            Points[i] = p with { X = p.X + dx, Y = p.Y + dy };
        }
        if (OriginalPoints != null)
        {
            for (int i = 0; i < OriginalPoints.Count; i++)
            {
                var p = OriginalPoints[i];
                OriginalPoints[i] = p with { X = p.X + dx, Y = p.Y + dy };
            }
        }
    }

    public void ScaleAround(double cx, double cy, double sx, double sy)
    {
        for (int i = 0; i < Points.Count; i++)
        {
            var p = Points[i];
            Points[i] = p with
            {
                X = cx + (p.X - cx) * sx,
                Y = cy + (p.Y - cy) * sy
            };
        }
        if (OriginalPoints != null)
        {
            for (int i = 0; i < OriginalPoints.Count; i++)
            {
                var p = OriginalPoints[i];
                OriginalPoints[i] = p with
                {
                    X = cx + (p.X - cx) * sx,
                    Y = cy + (p.Y - cy) * sy
                };
            }
        }
    }
}
