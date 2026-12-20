namespace BHT.Core.Models;

public readonly record struct InkPoint(
    double X,
    double Y,
    float Pressure = 0.5f,
    float TiltX = 0f,
    float TiltY = 0f,
    double TimestampMs = 0d)
{
    public double DistanceTo(in InkPoint other)
    {
        double dx = X - other.X;
        double dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

public readonly record struct WorldRect(double X, double Y, double Width, double Height)
{
    public static WorldRect Empty => new(0, 0, 0, 0);
    public bool IsEmpty => Width <= 0 && Height <= 0;
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width * 0.5;
    public double CenterY => Y + Height * 0.5;

    public bool Intersects(in WorldRect other)
    {
        return X <= other.Right && Right >= other.X &&
               Y <= other.Bottom && Bottom >= other.Y;
    }

    public bool Contains(double px, double py)
    {
        return px >= X && px <= Right && py >= Y && py <= Bottom;
    }

    public WorldRect Inflate(double margin) =>
        new(X - margin, Y - margin, Width + margin * 2, Height + margin * 2);

    public static WorldRect Union(in WorldRect a, in WorldRect b)
    {
        if (a.IsEmpty) return b;
        if (b.IsEmpty) return a;
        double minX = Math.Min(a.X, b.X);
        double minY = Math.Min(a.Y, b.Y);
        double maxX = Math.Max(a.Right, b.Right);
        double maxY = Math.Max(a.Bottom, b.Bottom);
        return new WorldRect(minX, minY, maxX - minX, maxY - minY);
    }
}
