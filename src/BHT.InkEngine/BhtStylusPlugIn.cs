using System.Windows;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using System.Windows.Media;
using BHT.Core.Models;

namespace BHT.InkEngine;

public readonly record struct RawStylusPacket(
    int StylusDeviceId,
    double ScreenX,
    double ScreenY,
    float Pressure,
    float TiltX,
    float TiltY,
    bool IsInverted,
    bool IsBarrelPressed,
    double TimestampMs);

/// <summary>
/// Real-Time Stylus plug-in capturing hardware pen packets on the dedicated Windows Stylus thread
/// for ultra-low latency writing, pressure sensitivity, tilt, inverted eraser, and palm rejection.
/// </summary>
public sealed class BhtStylusPlugIn : StylusPlugIn
{
    private DateTime _lastStylusActivityUtc = DateTime.MinValue;
    public bool IsStylusCurrentlyDown { get; private set; }
    public bool IsStylusRecentlyActive => (DateTime.UtcNow - _lastStylusActivityUtc).TotalMilliseconds < 650;

    public event Action<RawStylusPacket>? PacketDown;
    public event Action<RawStylusPacket>? PacketMove;
    public event Action<RawStylusPacket>? PacketUp;

    protected override void OnStylusDown(RawStylusInput rawStylusInput)
    {
        base.OnStylusDown(rawStylusInput);
        IsStylusCurrentlyDown = true;
        _lastStylusActivityUtc = DateTime.UtcNow;
        EmitPackets(rawStylusInput, PacketDown);
    }

    protected override void OnStylusMove(RawStylusInput rawStylusInput)
    {
        base.OnStylusMove(rawStylusInput);
        _lastStylusActivityUtc = DateTime.UtcNow;
        EmitPackets(rawStylusInput, PacketMove);
    }

    protected override void OnStylusUp(RawStylusInput rawStylusInput)
    {
        base.OnStylusUp(rawStylusInput);
        IsStylusCurrentlyDown = false;
        _lastStylusActivityUtc = DateTime.UtcNow;
        EmitPackets(rawStylusInput, PacketUp);
    }

    private static void EmitPackets(RawStylusInput rawStylusInput, Action<RawStylusPacket>? handler)
    {
        if (handler == null) return;
        var points = rawStylusInput.GetStylusPoints();
        if (points.Count == 0) return;

        bool isInverted = rawStylusInput.StylusDeviceId != 0 &&
                          (Stylus.CurrentStylusDevice?.Inverted ?? false);

        double nowMs = DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerMillisecond;

        foreach (StylusPoint sp in points)
        {
            float pressure = sp.HasProperty(StylusPointProperties.NormalPressure)
                ? sp.PressureFactor
                : 0.5f;

            float tiltX = 0f;
            if (sp.HasProperty(StylusPointProperties.XTiltOrientation))
                tiltX = sp.GetPropertyValue(StylusPointProperties.XTiltOrientation) / 100f;

            float tiltY = 0f;
            if (sp.HasProperty(StylusPointProperties.YTiltOrientation))
                tiltY = sp.GetPropertyValue(StylusPointProperties.YTiltOrientation) / 100f;

            bool barrel = sp.HasProperty(StylusPointProperties.BarrelButton) &&
                          sp.GetPropertyValue(StylusPointProperties.BarrelButton) != 0;

            handler(new RawStylusPacket(
                rawStylusInput.StylusDeviceId,
                sp.X,
                sp.Y,
                Math.Clamp(pressure, 0.05f, 1.0f),
                tiltX,
                tiltY,
                isInverted,
                barrel,
                nowMs));
        }
    }
}
