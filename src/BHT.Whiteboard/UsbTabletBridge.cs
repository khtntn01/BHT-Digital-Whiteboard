using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BHT.Whiteboard;

public sealed record TabletNetworkEndpoint(string Ip, string Label, bool IsWired, int Priority)
{
    public override string ToString() => Label;
}

public sealed record UsbBridgeResult(bool Success, string Message, string? WiredUrl = null, bool MissingAdb = false);

/// <summary>
/// Supports low-latency wired tablet connections:
/// 1. Android / Samsung Tab via USB cable (`adb reverse tcp:port tcp:port` + auto-open browser).
/// 2. iPad / Android via USB Tethering (Apple Mobile Device Ethernet / RNDIS) or USB-C Ethernet adapter.
/// </summary>
public static class UsbTabletBridge
{
    public const string AndroidPlatformToolsUrl = "https://developer.android.com/tools/releases/platform-tools";

    public static List<TabletNetworkEndpoint> GetPrioritizedEndpoints()
    {
        var list = new List<TabletNetworkEndpoint>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                string desc = $"{ni.Name} {ni.Description}".ToLowerInvariant();
                if (desc.Contains("vethernet") || desc.Contains("virtualbox") || desc.Contains("vmware") || desc.Contains("docker") || desc.Contains("wsl"))
                    continue;

                var props = ni.GetIPProperties();
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;

                    bool isUsbTether = desc.Contains("apple mobile device") || desc.Contains("rndis") ||
                                       desc.Contains("remote ndis") || desc.Contains("usb") ||
                                       desc.Contains("tethering") || ip.StartsWith("172.20.10.") ||
                                       ip.StartsWith("192.168.42.");

                    if (isUsbTether)
                        list.Add(new TabletNetworkEndpoint(ip, $"🔌 USB Có dây ({ip}) — {ni.Name}", true, 0));
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                        list.Add(new TabletNetworkEndpoint(ip, $"🔌 Dây mạng LAN ({ip}) — {ni.Name}", true, 1));
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                        list.Add(new TabletNetworkEndpoint(ip, $"📶 Wi‑Fi ({ip}) — {ni.Name}", false, 2));
                    else
                        list.Add(new TabletNetworkEndpoint(ip, $"🌐 Mạng ({ip}) — {ni.Name}", false, 3));
                }
            }
        }
        catch { }

        var distinct = list
            .GroupBy(e => e.Ip)
            .Select(g => g.OrderBy(x => x.Priority).First())
            .OrderBy(e => e.Priority)
            .ToList();

        if (distinct.Count == 0)
            distinct.Add(new TabletNetworkEndpoint("127.0.0.1", "🔌 Cáp USB / Localhost (127.0.0.1)", true, 0));

        return distinct;
    }

    public static string? FindAdbExecutable()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "adb.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "adb", "adb.exe"),
            Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk", "platform-tools", "adb.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "platform-tools", "adb.exe"),
            @"C:\platform-tools\adb.exe"
        };

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                try { candidates.Add(Path.Combine(dir.Trim(), "adb.exe")); } catch { }
            }
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    public static async Task<UsbBridgeResult> SetupAndroidUsbReverseAsync(int port, string pin, bool autoOpenBrowser = true)
    {
        string? adb = FindAdbExecutable();
        if (adb == null)
        {
            return new UsbBridgeResult(
                false,
                "Chưa tìm thấy công cụ adb.exe (Android Platform-Tools). Thầy/cô có thể:\n" +
                "• Cách A (không cần cài gì): Bật 'Chia sẻ kết nối USB / USB Tethering' trên máy tính bảng khi cắm cáp.\n" +
                "• Cách B (độ trễ thấp nhất qua ADB): Tải Google Platform-Tools giải nén vào C:\\platform-tools rồi bấm lại.",
                null,
                MissingAdb: true);
        }

        try
        {
            var devicesRes = await RunProcessAsync(adb, "devices");
            var lines = devicesRes.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Skip(1)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrEmpty(l))
                .ToList();

            if (lines.Count == 0)
            {
                return new UsbBridgeResult(
                    false,
                    "Chưa phát hiện máy tính bảng Android qua cáp USB.\nHãy cắm cáp USB truyền dữ liệu và bật 'Gỡ lỗi USB (USB Debugging)' trong Tùy chọn nhà phát triển.");
            }

            if (lines.Any(l => l.EndsWith("unauthorized", StringComparison.OrdinalIgnoreCase)))
            {
                return new UsbBridgeResult(
                    false,
                    "Máy tính bảng đang chờ cấp quyền. Hãy nhìn màn hình máy tính bảng và bấm 'Cho phép gỡ lỗi USB' rồi thử lại.");
            }

            if (!lines.Any(l => l.EndsWith("device", StringComparison.OrdinalIgnoreCase)))
            {
                return new UsbBridgeResult(false, $"Thiết bị chưa sẵn sàng: {string.Join("; ", lines)}");
            }

            var revRes = await RunProcessAsync(adb, $"reverse tcp:{port} tcp:{port}");
            if (revRes.ExitCode != 0)
            {
                return new UsbBridgeResult(false, $"Không thể thiết lập đường truyền USB (adb reverse): {revRes.Output} {revRes.Error}".Trim());
            }

            string wiredUrl = $"http://127.0.0.1:{port}/?pin={pin}&wired=1";
            if (autoOpenBrowser)
            {
                _ = await RunProcessAsync(adb, $"shell am start -a android.intent.action.VIEW -d \"{wiredUrl}\"");
            }

            return new UsbBridgeResult(
                true,
                $"✅ Đã kết nối cáp USB có dây thành công (độ trễ siêu thấp)! Nếu trình duyệt chưa tự mở, hãy mở:\n{wiredUrl}",
                wiredUrl);
        }
        catch (Exception ex)
        {
            return new UsbBridgeResult(false, $"Lỗi thiết lập kết nối USB: {ex.Message}");
        }
    }

    public static async Task RemoveAndroidUsbReverseAsync(int port)
    {
        string? adb = FindAdbExecutable();
        if (adb == null || port <= 0) return;
        try
        {
            await RunProcessAsync(adb, $"reverse --remove tcp:{port}");
        }
        catch { }
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunProcessAsync(string fileName, string args)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };
        proc.Start();
        string stdout = await proc.StandardOutput.ReadToEndAsync();
        string stderr = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, stdout, stderr);
    }
}
