using BHT.Core.Models;

namespace BHT.Core.Canvas;

public sealed class InfiniteCanvasTransform
{
    public const double MinZoom = 0.10;
    public const double MaxZoom = 8.00;

    public double PanX { get; set; }
    public double PanY { get; set; }
    public double Zoom { get; set; } = 1.0;

    public void ScreenToWorld(double sx, double sy, out double wx, out double wy)
    {
        wx = (sx - PanX) / Zoom;
        wy = (sy - PanY) / Zoom;
    }

    public void WorldToScreen(double wx, double wy, out double sx, out double sy)
    {
        sx = wx * Zoom + PanX;
        sy = wy * Zoom + PanY;
    }

    public void ZoomAtScreenPoint(double factor, double screenX, double screenY)
    {
        double oldZoom = Zoom;
        double newZoom = Math.Clamp(oldZoom * factor, MinZoom, MaxZoom);
        if (Math.Abs(newZoom - oldZoom) < 1e-6) return;

        // Keep world point under (screenX, screenY) invariant
        double wx = (screenX - PanX) / oldZoom;
        double wy = (screenY - PanY) / oldZoom;
        Zoom = newZoom;
        PanX = screenX - wx * newZoom;
        PanY = screenY - wy * newZoom;
    }

    public void SetZoomAtCenter(double targetZoom, double viewportWidth, double viewportHeight)
    {
        double factor = targetZoom / Zoom;
        ZoomAtScreenPoint(factor, viewportWidth * 0.5, viewportHeight * 0.5);
    }

    public void PanByScreenDelta(double dx, double dy)
    {
        PanX += dx;
        PanY += dy;
    }

    public void LoadFromPage(BoardPage page)
    {
        PanX = page.ViewportPanX;
        PanY = page.ViewportPanY;
        Zoom = Math.Clamp(page.ViewportZoom <= 0 ? 1.0 : page.ViewportZoom, MinZoom, MaxZoom);
    }

    public void SaveToPage(BoardPage page)
    {
        page.ViewportPanX = PanX;
        page.ViewportPanY = PanY;
        page.ViewportZoom = Zoom;
    }
}
