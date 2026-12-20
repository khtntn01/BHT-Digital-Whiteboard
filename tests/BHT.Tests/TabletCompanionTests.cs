using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using BHT.Core.Models;
using BHT.Whiteboard;

namespace BHT.Tests;

public class TabletCompanionTests
{
    [Fact]
    public void WebSocketAcceptKey_MatchesRfc6455Vector()
    {
        // RFC 6455 Section 1.3 official test vector
        string accept = TabletCompanionServer.ComputeWebSocketAcceptKey("dGhlIHNhbXBsZSBub25jZQ==");
        Assert.Equal("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", accept);
    }

    [Fact]
    public void GenerateQrPngBytes_ProducesValidPngSignature()
    {
        byte[] png = TabletCompanionServer.GenerateQrPngBytes("http://192.168.1.50:5858/?pin=1234", 8);
        Assert.True(png.Length > 200);
        // PNG magic bytes: 89 50 4E 47
        Assert.Equal(0x89, png[0]);
        Assert.Equal(0x50, png[1]);
        Assert.Equal(0x4E, png[2]);
        Assert.Equal(0x47, png[3]);
    }

    [Fact]
    public async Task TabletServer_EnforcesPin_ServesHtmlAndSnapshot_AndStreamsStrokesOverWebSocket()
    {
        using var server = new TabletCompanionServer();
        server.SnapshotProvider = () => new TabletSnapshotResult
        {
            JpegBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 },
            WorldBounds = new WorldRect(0, 0, 1280, 720),
            PageIndex = 0,
            PageCount = 2
        };
        server.SyncInfoProvider = () => (0, 2, new WorldRect(0, 0, 1280, 720));

        var beganTcs = new TaskCompletionSource<StrokeData>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ptsTcs = new TaskCompletionSource<List<InkPoint>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var endTcs = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var eraseTcs = new TaskCompletionSource<TabletEraseArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cmdTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        server.StrokeBegan += a => beganTcs.TrySetResult(a.Stroke);
        server.StrokePointsAdded += a => ptsTcs.TrySetResult(a.Points);
        server.StrokeEnded += id => endTcs.TrySetResult(id);
        server.EraseRequested += a => eraseTcs.TrySetResult(a);
        server.CommandRequested += c => cmdTcs.TrySetResult(c);

        server.Start(preferredPort: 0);
        Assert.True(server.IsRunning);
        Assert.True(server.Port > 0);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        string baseUrl = $"http://127.0.0.1:{server.Port}";

        // Wrong PIN rejected
        var denied = await http.GetAsync($"{baseUrl}/?pin=0000");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // Right PIN serves HTML
        var okHtml = await http.GetAsync($"{baseUrl}/?pin={server.Pin}");
        Assert.Equal(HttpStatusCode.OK, okHtml.StatusCode);
        string html = await okHtml.Content.ReadAsStringAsync();
        Assert.Contains("BHT Digital Whiteboard", html);
        Assert.Contains("Bút bi", html);

        // Snapshot endpoint works
        var snapResp = await http.GetAsync($"{baseUrl}/snapshot?pin={server.Pin}");
        Assert.Equal(HttpStatusCode.OK, snapResp.StatusCode);
        Assert.Equal("image/jpeg", snapResp.Content.Headers.ContentType?.MediaType);
        byte[] snapBytes = await snapResp.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, snapBytes);

        // Real WebSocket round-trip
        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/ws?pin={server.Pin}"), CancellationToken.None);

        // Expect initial sync frame
        var recvBuf = new byte[4096];
        var syncRecv = await ws.ReceiveAsync(recvBuf, CancellationToken.None);
        string syncJson = Encoding.UTF8.GetString(recvBuf, 0, syncRecv.Count);
        Assert.Contains("\"type\":\"sync\"", syncJson);

        Guid strokeId = Guid.NewGuid();
        async Task SendJsonAsync(object payload)
        {
            byte[] data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
            await ws.SendAsync(data, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        await SendJsonAsync(new { type = "stroke_begin", id = strokeId, penType = "Fountain", color = "#FF1D4ED8", thickness = 4.0, opacity = 1.0, x = 100.0, y = 200.0, p = 0.7, tx = 1.0, ty = -2.0, t = 1234L });
        await SendJsonAsync(new { type = "stroke_points", id = strokeId, pts = new[] { new[] { 120.0, 210.0, 0.8, 1.0, -1.0, 1250.0 } } });
        await SendJsonAsync(new { type = "stroke_end", id = strokeId });
        await SendJsonAsync(new { type = "erase_at", x = 110.0, y = 205.0, radius = 24.0 });
        await SendJsonAsync(new { type = "undo" });

        var began = await beganTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var pts = await ptsTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var endedId = await endTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var erased = await eraseTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var cmd = await cmdTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(strokeId, began.Id);
        Assert.Equal(PenType.Fountain, began.PenType);
        Assert.Equal("#FF1D4ED8", began.ColorHex);
        Assert.Single(pts);
        Assert.Equal(120.0, pts[0].X);
        Assert.Equal(strokeId, endedId);
        Assert.Equal(110.0, erased.WorldX);
        Assert.Equal("undo", cmd);

        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        server.Stop();
    }

    [Fact]
    public void UsbTabletBridge_PrioritizesEndpointsAndBuildsWiredUrl()
    {
        var endpoints = UsbTabletBridge.GetPrioritizedEndpoints();
        Assert.NotEmpty(endpoints);
        // Must remain sorted by priority (wired USB/LAN before Wi-Fi)
        for (int i = 1; i < endpoints.Count; i++)
            Assert.True(endpoints[i - 1].Priority <= endpoints[i].Priority);

        using var server = new TabletCompanionServer();
        server.Start(preferredPort: 0);
        string wiredUrl = server.BuildPairingUrl("127.0.0.1", wired: true);
        Assert.EndsWith("&wired=1", wiredUrl);
        string html = TabletCompanionHtml.BuildPageHtml(server.Pin);
        Assert.Contains("desynchronized", html);
        Assert.Contains("USB Cực nhạy", html);
        server.Stop();
    }
}
