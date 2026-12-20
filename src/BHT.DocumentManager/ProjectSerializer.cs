using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using BHT.Core.Models;

namespace BHT.DocumentManager;

public static class ProjectSerializer
{
    public const string FileExtension = ".bhtwb";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void Save(BoardDocument document, string filePath)
    {
        document.ModifiedAtUtc = DateTime.UtcNow;
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = filePath + ".tmp";
        var json = JsonSerializer.Serialize(document, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);

        using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
        {
            gz.Write(bytes, 0, bytes.Length);
        }

        File.Move(tempPath, filePath, overwrite: true);
    }

    public static BoardDocument Load(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Không tìm thấy tệp dự án bảng viết.", filePath);

        byte[] raw = File.ReadAllBytes(filePath);
        string json;

        // Detect GZip magic header 0x1F 0x8B; fallback to plain UTF-8 JSON for readability/backwards compatibility
        if (raw.Length >= 2 && raw[0] == 0x1F && raw[1] == 0x8B)
        {
            using var ms = new MemoryStream(raw);
            using var gz = new GZipStream(ms, CompressionMode.Decompress);
            using var reader = new StreamReader(gz, Encoding.UTF8);
            json = reader.ReadToEnd();
        }
        else
        {
            json = Encoding.UTF8.GetString(raw);
        }

        var doc = JsonSerializer.Deserialize<BoardDocument>(json, JsonOptions);
        if (doc == null)
            throw new InvalidDataException("Tệp dự án không hợp lệ hoặc bị hỏng.");

        if (doc.Pages.Count == 0)
            doc.Pages.Add(new BoardPage());

        return doc;
    }
}
