using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BHT.Core.Models;
using QRCoder;

namespace BHT.Whiteboard;

public sealed class TabletStrokeBeginArgs
{
    public required StrokeData Stroke { get; init; }
}

public sealed class TabletStrokePointsArgs
{
    public required Guid StrokeId { get; init; }
    public required List<InkPoint> Points { get; init; }
}

public sealed class TabletEraseArgs
{
    public required double WorldX { get; init; }
    public required double WorldY { get; init; }
    public required double WorldRadius { get; init; }
}

public sealed class TabletSnapshotResult
{
    public required byte[] JpegBytes { get; init; }
    public required WorldRect WorldBounds { get; init; }
    public required int PageIndex { get; init; }
    public required int PageCount { get; init; }
}

/// <summary>
/// Zero-admin LAN HTTP + RFC 6455 WebSocket server letting teachers pair any iPad / Android tablet
/// (Apple Pencil, S Pen, or touch) to write directly onto BHT Digital Whiteboard in real time over Wi-Fi.
/// </summary>
public sealed class TabletCompanionServer : IDisposable
{
    private const string WsMagicGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    private readonly object _syncLock = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private readonly ConcurrentDictionary<Guid, WsClient> _clients = new();
    private readonly object _ackLock = new();
    private readonly LinkedList<string> _ackedStrokeIds = new();
    private const int MaxAckedIds = 48;
    private int _syncSeq;

    public bool IsRunning => _listener != null;
    public int Port { get; private set; }
    public string Pin { get; private set; } = "";
    public int ConnectedClientCount => _clients.Count;

    public Func<TabletSnapshotResult>? SnapshotProvider { get; set; }
    public Func<(int PageIndex, int PageCount, WorldRect WorldBounds)>? SyncInfoProvider { get; set; }

    public event Action<int>? ClientCountChanged;
    public event Action<TabletStrokeBeginArgs>? StrokeBegan;
    public event Action<TabletStrokePointsArgs>? StrokePointsAdded;
    public event Action<Guid>? StrokeEnded;
    public event Action<Guid>? StrokeCanceled;
    public event Action<TabletEraseArgs>? EraseRequested;
    public event Action<string>? CommandRequested; // undo, redo, page_prev, page_next, page_add, request_sync

    public static List<string> GetLocalLanIPv4Addresses() =>
        UsbTabletBridge.GetPrioritizedEndpoints().Select(e => e.Ip).ToList();

    public static byte[] GenerateQrPngBytes(string text, int pixelsPerModule = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    public static string ComputeWebSocketAcceptKey(string secWebSocketKey)
    {
        byte[] sha1 = SHA1.HashData(Encoding.UTF8.GetBytes(secWebSocketKey.Trim() + WsMagicGuid));
        return Convert.ToBase64String(sha1);
    }

    public string BuildPairingUrl(string hostIp, bool wired = false) =>
        wired ? $"http://{hostIp}:{Port}/?pin={Pin}&wired=1" : $"http://{hostIp}:{Port}/?pin={Pin}";

    public void Start(int preferredPort = 5858)
    {
        lock (_syncLock)
        {
            if (_listener != null) return;
            Pin = RandomNumberGenerator.GetInt32(1000, 9999).ToString();

            TcpListener? listener = null;
            int chosenPort = preferredPort;
            foreach (int p in new[] { preferredPort, preferredPort + 1, preferredPort + 2, 0 })
            {
                try
                {
                    var cand = new TcpListener(IPAddress.Any, p);
                    cand.Start();
                    listener = cand;
                    chosenPort = ((IPEndPoint)cand.LocalEndpoint).Port;
                    break;
                }
                catch { }
            }

            if (listener == null)
                throw new InvalidOperationException("Không thể mở cổng mạng LAN cho kết nối máy tính bảng.");

            _listener = listener;
            Port = chosenPort;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _ = Task.Run(() => AcceptLoopAsync(listener, ct), ct);
        }
    }

    public void Stop()
    {
        lock (_syncLock)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            try { _listener?.Stop(); } catch { }
            _listener = null;

            foreach (var kv in _clients)
                kv.Value.Dispose();
            _clients.Clear();
        }
        ClientCountChanged?.Invoke(0);
    }

    public void RecordAckedStroke(Guid strokeId)
    {
        lock (_ackLock)
        {
            string s = strokeId.ToString();
            _ackedStrokeIds.AddLast(s);
            while (_ackedStrokeIds.Count > MaxAckedIds)
                _ackedStrokeIds.RemoveFirst();
        }
    }

    public List<string> GetAckedStrokeIdsSnapshot()
    {
        lock (_ackLock)
            return _ackedStrokeIds.ToList();
    }

    public static byte[] BuildBinaryMirrorFrame(TabletSnapshotResult snap, int seq, IReadOnlyList<string>? ackedStrokeIds = null)
    {
        string headerJson = JsonSerializer.Serialize(new
        {
            type = "frame",
            pageIndex = snap.PageIndex,
            pageCount = snap.PageCount,
            worldX = snap.WorldBounds.X,
            worldY = snap.WorldBounds.Y,
            worldW = Math.Max(1, snap.WorldBounds.Width),
            worldH = Math.Max(1, snap.WorldBounds.Height),
            seq,
            acked = ackedStrokeIds ?? Array.Empty<string>()
        });
        byte[] headerBytes = Encoding.UTF8.GetBytes(headerJson);
        int headerLen = headerBytes.Length;
        byte[] frame = new byte[4 + headerLen + snap.JpegBytes.Length];
        frame[0] = (byte)((headerLen >> 24) & 0xFF);
        frame[1] = (byte)((headerLen >> 16) & 0xFF);
        frame[2] = (byte)((headerLen >> 8) & 0xFF);
        frame[3] = (byte)(headerLen & 0xFF);
        Buffer.BlockCopy(headerBytes, 0, frame, 4, headerLen);
        Buffer.BlockCopy(snap.JpegBytes, 0, frame, 4 + headerLen, snap.JpegBytes.Length);
        return frame;
    }

    public void BroadcastFrame(TabletSnapshotResult snap, IReadOnlyList<string>? ackedStrokeIds = null)
    {
        if (!IsRunning || _clients.IsEmpty || snap.JpegBytes.Length == 0) return;
        int seq = Interlocked.Increment(ref _syncSeq);
        byte[] payload = BuildBinaryMirrorFrame(snap, seq, ackedStrokeIds ?? GetAckedStrokeIdsSnapshot());
        foreach (var client in _clients.Values)
            client.EnqueueLatestBinaryFrame(payload);
    }

    public void BroadcastSync()
    {
        if (!IsRunning || _clients.IsEmpty || SyncInfoProvider == null) return;
        var (idx, cnt, bounds) = SyncInfoProvider();
        int seq = Interlocked.Increment(ref _syncSeq);
        string json = JsonSerializer.Serialize(new
        {
            type = "sync",
            pageIndex = idx,
            pageCount = cnt,
            worldX = bounds.X,
            worldY = bounds.Y,
            worldW = Math.Max(1, bounds.Width),
            worldH = Math.Max(1, bounds.Height),
            seq,
            acked = GetAckedStrokeIdsSnapshot()
        });

        foreach (var client in _clients.Values)
            _ = client.SendTextAsync(json);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var tcp = await listener.AcceptTcpClientAsync(ct);
                tcp.NoDelay = true;
                _ = Task.Run(() => HandleClientAsync(tcp, ct), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { }
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, CancellationToken ct)
    {
        try
        {
            using var stream = tcp.GetStream();
            var req = await ReadHttpRequestAsync(stream, ct);
            if (req == null) { tcp.Close(); return; }

            var (path, query, headers) = req.Value;
            string reqPin = ExtractPin(query, headers);
            if (!string.Equals(reqPin, Pin, StringComparison.Ordinal))
            {
                await WriteHttpResponseAsync(stream, "403 Forbidden", "text/plain; charset=utf-8",
                    Encoding.UTF8.GetBytes("Sai mã PIN kết nối. Vui lòng quét lại mã QR trên màn hình BHT Digital Whiteboard."), null);
                tcp.Close();
                return;
            }

            if (path == "/ws" &&
                headers.TryGetValue("sec-websocket-key", out var wsKey) &&
                !string.IsNullOrWhiteSpace(wsKey))
            {
                string accept = ComputeWebSocketAcceptKey(wsKey);
                string handshake =
                    "HTTP/1.1 101 Switching Protocols\r\n" +
                    "Upgrade: websocket\r\n" +
                    "Connection: Upgrade\r\n" +
                    $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(handshake), ct);

                var wsClient = new WsClient(tcp, stream);
                _clients[wsClient.Id] = wsClient;
                ClientCountChanged?.Invoke(_clients.Count);
                try
                {
                    BroadcastSync();
                    if (SnapshotProvider != null)
                    {
                        try
                        {
                            var initialSnap = SnapshotProvider();
                            int seq = Interlocked.Increment(ref _syncSeq);
                            wsClient.EnqueueLatestBinaryFrame(BuildBinaryMirrorFrame(initialSnap, seq, GetAckedStrokeIdsSnapshot()));
                        }
                        catch { }
                    }
                    await RunWebSocketLoopAsync(wsClient, ct);
                }
                finally
                {
                    _clients.TryRemove(wsClient.Id, out _);
                    wsClient.Dispose();
                    ClientCountChanged?.Invoke(_clients.Count);
                }
                return;
            }

            if (path == "/snapshot")
            {
                if (SnapshotProvider == null)
                {
                    await WriteHttpResponseAsync(stream, "503 Service Unavailable", "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes("Canvas unavailable"), null);
                }
                else
                {
                    var snap = SnapshotProvider();
                    var extra = new Dictionary<string, string>
                    {
                        ["Cache-Control"] = "no-store, no-cache, must-revalidate",
                        ["X-Page-Index"] = snap.PageIndex.ToString(),
                        ["X-Page-Count"] = snap.PageCount.ToString()
                    };
                    await WriteHttpResponseAsync(stream, "200 OK", "image/jpeg", snap.JpegBytes, extra);
                }
                tcp.Close();
                return;
            }

            if (path == "/" || path == "/index.html")
            {
                byte[] html = Encoding.UTF8.GetBytes(TabletCompanionHtml.BuildPageHtml(Pin));
                var extra = new Dictionary<string, string>
                {
                    ["Set-Cookie"] = $"bht_pin={Pin}; Path=/; SameSite=Lax",
                    ["Cache-Control"] = "no-store"
                };
                await WriteHttpResponseAsync(stream, "200 OK", "text/html; charset=utf-8", html, extra);
                tcp.Close();
                return;
            }

            await WriteHttpResponseAsync(stream, "404 Not Found", "text/plain; charset=utf-8",
                Encoding.UTF8.GetBytes("Not found"), null);
            tcp.Close();
        }
        catch
        {
            try { tcp.Close(); } catch { }
        }
    }

    private async Task RunWebSocketLoopAsync(WsClient client, CancellationToken ct)
    {
        var stream = client.Stream;
        var headerBuf = new byte[2];
        while (!ct.IsCancellationRequested)
        {
            if (!await ReadExactAsync(stream, headerBuf, ct)) break;
            int opcode = headerBuf[0] & 0x0F;
            bool masked = (headerBuf[1] & 0x80) != 0;
            long payloadLen = headerBuf[1] & 0x7F;

            if (payloadLen == 126)
            {
                var ext = new byte[2];
                if (!await ReadExactAsync(stream, ext, ct)) break;
                payloadLen = (ext[0] << 8) | ext[1];
            }
            else if (payloadLen == 127)
            {
                var ext = new byte[8];
                if (!await ReadExactAsync(stream, ext, ct)) break;
                payloadLen = 0;
                for (int i = 0; i < 8; i++) payloadLen = (payloadLen << 8) | ext[i];
            }

            if (payloadLen > 4 * 1024 * 1024) break; // safety cap 4 MB

            byte[] mask = new byte[4];
            if (masked && !await ReadExactAsync(stream, mask, ct)) break;

            var payload = new byte[payloadLen];
            if (payloadLen > 0 && !await ReadExactAsync(stream, payload, ct)) break;

            if (masked)
            {
                for (int i = 0; i < payload.Length; i++)
                    payload[i] ^= mask[i & 3];
            }

            if (opcode == 0x8)
            {
                await client.SendFrameAsync(0x8, payload.Length >= 2 ? payload[..2] : Array.Empty<byte>());
                break; // Close frame echoed cleanly per RFC 6455
            }
            if (opcode == 0x9) { await client.SendFrameAsync(0xA, payload); continue; } // Ping -> Pong
            if (opcode == 0x1)
            {
                string json = Encoding.UTF8.GetString(payload);
                HandleClientMessage(json);
            }
        }
    }

    private void HandleClientMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string type = root.TryGetProperty("type", out var tEl) ? tEl.GetString() ?? "" : "";

            switch (type)
            {
                case "stroke_begin":
                {
                    Guid id = root.TryGetProperty("id", out var idEl) && Guid.TryParse(idEl.GetString(), out var g) ? g : Guid.NewGuid();
                    string penStr = root.TryGetProperty("penType", out var pEl) ? pEl.GetString() ?? "Regular" : "Regular";
                    if (!Enum.TryParse<PenType>(penStr, true, out var penType)) penType = PenType.Regular;
                    string color = root.TryGetProperty("color", out var cEl) ? cEl.GetString() ?? "#FF111827" : "#FF111827";
                    double thick = root.TryGetProperty("thickness", out var thEl) ? thEl.GetDouble() : 3.5;
                    double op = root.TryGetProperty("opacity", out var opEl) ? opEl.GetDouble() : 1.0;

                    var stroke = new StrokeData
                    {
                        Id = id,
                        PenType = penType,
                        ColorHex = color,
                        Thickness = Math.Clamp(thick, 0.5, 48),
                        Opacity = Math.Clamp(op, 0.1, 1.0),
                        UsePressure = penType == PenType.Fountain
                    };
                    double x = root.GetProperty("x").GetDouble();
                    double y = root.GetProperty("y").GetDouble();
                    float p = root.TryGetProperty("p", out var prEl) ? (float)prEl.GetDouble() : 0.5f;
                    float tx = root.TryGetProperty("tx", out var txEl) ? (float)txEl.GetDouble() : 0f;
                    float ty = root.TryGetProperty("ty", out var tyEl) ? (float)tyEl.GetDouble() : 0f;
                    long ts = root.TryGetProperty("t", out var tsEl) ? tsEl.GetInt64() : 0;
                    stroke.Points.Add(new InkPoint(x, y, p, tx, ty, ts));

                    StrokeBegan?.Invoke(new TabletStrokeBeginArgs { Stroke = stroke });
                    break;
                }
                case "stroke_points":
                {
                    if (!root.TryGetProperty("id", out var idEl) || !Guid.TryParse(idEl.GetString(), out var id)) return;
                    if (!root.TryGetProperty("pts", out var ptsEl) || ptsEl.ValueKind != JsonValueKind.Array) return;
                    var pts = new List<InkPoint>(ptsEl.GetArrayLength());
                    foreach (var arr in ptsEl.EnumerateArray())
                    {
                        if (arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() < 2) continue;
                        double x = arr[0].GetDouble();
                        double y = arr[1].GetDouble();
                        float p = arr.GetArrayLength() > 2 ? (float)arr[2].GetDouble() : 0.5f;
                        float tx = arr.GetArrayLength() > 3 ? (float)arr[3].GetDouble() : 0f;
                        float ty = arr.GetArrayLength() > 4 ? (float)arr[4].GetDouble() : 0f;
                        long ts = arr.GetArrayLength() > 5 ? arr[5].GetInt64() : 0;
                        pts.Add(new InkPoint(x, y, p, tx, ty, ts));
                    }
                    if (pts.Count > 0)
                        StrokePointsAdded?.Invoke(new TabletStrokePointsArgs { StrokeId = id, Points = pts });
                    break;
                }
                case "stroke_end":
                {
                    if (root.TryGetProperty("id", out var idEl) && Guid.TryParse(idEl.GetString(), out var id))
                        StrokeEnded?.Invoke(id);
                    break;
                }
                case "stroke_cancel":
                {
                    if (root.TryGetProperty("id", out var idEl) && Guid.TryParse(idEl.GetString(), out var id))
                        StrokeCanceled?.Invoke(id);
                    break;
                }
                case "erase_at":
                {
                    double x = root.GetProperty("x").GetDouble();
                    double y = root.GetProperty("y").GetDouble();
                    double r = root.TryGetProperty("radius", out var rEl) ? rEl.GetDouble() : 20.0;
                    EraseRequested?.Invoke(new TabletEraseArgs { WorldX = x, WorldY = y, WorldRadius = Math.Clamp(r, 4, 150) });
                    break;
                }
                case "undo":
                case "redo":
                case "page_prev":
                case "page_next":
                case "page_add":
                case "request_sync":
                    CommandRequested?.Invoke(type);
                    break;
            }
        }
        catch { }
    }

    private static string ExtractPin(string query, Dictionary<string, string> headers)
    {
        if (!string.IsNullOrEmpty(query))
        {
            foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2 && string.Equals(kv[0], "pin", StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(kv[1]);
            }
        }
        if (headers.TryGetValue("cookie", out var cookieHeader))
        {
            foreach (var part in cookieHeader.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Trim().Split('=', 2);
                if (kv.Length == 2 && string.Equals(kv[0], "bht_pin", StringComparison.OrdinalIgnoreCase))
                    return kv[1].Trim();
            }
        }
        return "";
    }

    private static async Task<(string Path, string Query, Dictionary<string, string> Headers)?> ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var ms = new MemoryStream();
        var buf = new byte[1];
        int match = 0;
        while (ms.Length < 16384 && await stream.ReadAsync(buf.AsMemory(0, 1), ct) == 1)
        {
            byte b = buf[0];
            ms.WriteByte(b);
            if ((match == 0 || match == 2) && b == '\r') match++;
            else if ((match == 1 || match == 3) && b == '\n') match++;
            else match = (b == '\r') ? 1 : 0;
            if (match == 4) break;
        }
        if (match != 4) return null;

        string raw = Encoding.ASCII.GetString(ms.ToArray());
        var lines = raw.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return null;

        var reqLine = lines[0].Split(' ');
        if (reqLine.Length < 2) return null;
        string target = reqLine[1];
        int qIdx = target.IndexOf('?');
        string path = qIdx >= 0 ? target[..qIdx] : target;
        string query = qIdx >= 0 ? target[qIdx..] : "";

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < lines.Length; i++)
        {
            int col = lines[i].IndexOf(':');
            if (col > 0)
                headers[lines[i][..col].Trim()] = lines[i][(col + 1)..].Trim();
        }
        return (path, query, headers);
    }

    private static async Task WriteHttpResponseAsync(
        NetworkStream stream, string status, string contentType, byte[] body, Dictionary<string, string>? extraHeaders)
    {
        var sb = new StringBuilder();
        sb.Append($"HTTP/1.1 {status}\r\n");
        sb.Append($"Content-Type: {contentType}\r\n");
        sb.Append($"Content-Length: {body.Length}\r\n");
        sb.Append("Connection: close\r\n");
        if (extraHeaders != null)
        {
            foreach (var kv in extraHeaders)
                sb.Append($"{kv.Key}: {kv.Value}\r\n");
        }
        sb.Append("\r\n");
        await stream.WriteAsync(Encoding.ASCII.GetBytes(sb.ToString()));
        if (body.Length > 0) await stream.WriteAsync(body);
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read, buffer.Length - read), ct);
            if (n <= 0) return false;
            read += n;
        }
        return true;
    }

    public void Dispose() => Stop();

    private sealed class WsClient : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        public TcpClient Tcp { get; }
        public NetworkStream Stream { get; }
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private byte[]? _pendingBinaryFrame;
        private int _binaryPumpRunning;
        private volatile bool _disposed;

        public WsClient(TcpClient tcp, NetworkStream stream)
        {
            Tcp = tcp;
            Stream = stream;
        }

        public Task SendTextAsync(string text) => SendFrameAsync(0x1, Encoding.UTF8.GetBytes(text));

        public void EnqueueLatestBinaryFrame(byte[] payload)
        {
            if (_disposed) return;
            Volatile.Write(ref _pendingBinaryFrame, payload);
            PumpBinaryLoop();
        }

        private void PumpBinaryLoop()
        {
            if (_disposed || Interlocked.CompareExchange(ref _binaryPumpRunning, 1, 0) != 0) return;
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!_disposed)
                    {
                        var next = Interlocked.Exchange(ref _pendingBinaryFrame, null);
                        if (next == null) break;
                        await SendFrameAsync(0x2, next);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _binaryPumpRunning, 0);
                    if (!_disposed && Volatile.Read(ref _pendingBinaryFrame) != null)
                        PumpBinaryLoop();
                }
            });
        }

        public async Task SendFrameAsync(byte opcode, byte[] payload)
        {
            if (_disposed) return;
            await _writeLock.WaitAsync();
            try
            {
                if (_disposed) return;
                using var ms = new MemoryStream(payload.Length + 10);
                ms.WriteByte((byte)(0x80 | opcode));
                if (payload.Length <= 125)
                {
                    ms.WriteByte((byte)payload.Length);
                }
                else if (payload.Length <= ushort.MaxValue)
                {
                    ms.WriteByte(126);
                    ms.WriteByte((byte)(payload.Length >> 8));
                    ms.WriteByte((byte)(payload.Length & 0xFF));
                }
                else
                {
                    ms.WriteByte(127);
                    ulong len = (ulong)payload.Length;
                    for (int i = 7; i >= 0; i--)
                        ms.WriteByte((byte)((len >> (8 * i)) & 0xFF));
                }
                if (payload.Length > 0) ms.Write(payload, 0, payload.Length);
                var frame = ms.ToArray();
                await Stream.WriteAsync(frame);
            }
            catch { }
            finally { _writeLock.Release(); }
        }

        public void Dispose()
        {
            _disposed = true;
            Volatile.Write(ref _pendingBinaryFrame, null);
            try { Tcp.Close(); } catch { }
            try { _writeLock.Dispose(); } catch { }
        }
    }
}
