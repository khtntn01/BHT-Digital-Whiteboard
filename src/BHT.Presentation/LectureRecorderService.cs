using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BHT.ExportEngine;

namespace BHT.Presentation;

public sealed class LectureRecorderService : IDisposable
{
    private readonly DispatcherTimer _timer;
    private MjpegAviWriter? _writer;
    private Func<FrameworkElement?>? _captureTargetProvider;
    private int _width;
    private int _height;

    public bool IsRecording { get; private set; }
    public string? OutputPath { get; private set; }
    public int FramesCaptured { get; private set; }

    public event EventHandler<int>? FrameRecorded;

    public LectureRecorderService(int fps = 8)
    {
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, fps))
        };
        _timer.Tick += (_, _) => CaptureSingleFrame();
    }

    public void Start(string outputAviPath, FrameworkElement targetVisual, int fps = 8)
    {
        if (IsRecording) Stop();

        _width = Math.Max(320, ((int)targetVisual.ActualWidth / 2) * 2);
        _height = Math.Max(240, ((int)targetVisual.ActualHeight / 2) * 2);
        _captureTargetProvider = () => targetVisual;
        OutputPath = outputAviPath;
        FramesCaptured = 0;

        _writer = new MjpegAviWriter(outputAviPath, _width, _height, fps);
        _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, fps));
        IsRecording = true;
        _timer.Start();
    }

    private void CaptureSingleFrame()
    {
        if (!IsRecording || _writer == null) return;
        var el = _captureTargetProvider?.Invoke();
        if (el == null || el.ActualWidth <= 0 || el.ActualHeight <= 0) return;

        try
        {
            var rtb = new RenderTargetBitmap(_width, _height, 96, 96, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var vb = new VisualBrush(el);
                dc.DrawRectangle(vb, null, new Rect(0, 0, _width, _height));
            }
            rtb.Render(dv);
            byte[] jpg = BoardPageRenderer.EncodeJpeg(rtb, 80);
            _writer.WriteJpegFrame(jpg);
            FramesCaptured++;
            FrameRecorded?.Invoke(this, FramesCaptured);
        }
        catch { }
    }

    public void Stop()
    {
        _timer.Stop();
        IsRecording = false;
        _writer?.Dispose();
        _writer = null;
    }

    public void Dispose() => Stop();
}
