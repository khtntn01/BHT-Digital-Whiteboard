using System.IO;
using System.Text;

namespace BHT.Presentation;

/// <summary>
/// Pure C# zero-dependency RIFF MJPEG AVI writer so lecture recordings play natively on Windows 10/11.
/// </summary>
public sealed class MjpegAviWriter : IDisposable
{
    private readonly BinaryWriter _writer;
    private readonly FileStream _stream;
    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private readonly List<(uint Offset, uint Length)> _indexEntries = new();
    private long _moviListStart;
    private long _avihFramesOffset;
    private long _strhLengthOffset;
    private long _riffSizeOffset;
    private long _moviSizeOffset;
    private int _frameCount;
    private bool _disposed;

    public MjpegAviWriter(string outputPath, int width, int height, int fps = 10)
    {
        _width = width;
        _height = height;
        _fps = Math.Max(1, fps);

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        _stream = new FileStream(outputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        _writer = new BinaryWriter(_stream, Encoding.ASCII, leaveOpen: false);
        WriteHeader();
    }

    private void WriteHeader()
    {
        WriteTag("RIFF");
        _riffSizeOffset = _stream.Position;
        _writer.Write(0u);
        WriteTag("AVI ");

        // LIST hdrl
        WriteTag("LIST");
        long hdrlSizePos = _stream.Position;
        _writer.Write(0u);
        WriteTag("hdrl");

        // avih
        WriteTag("avih");
        _writer.Write(56u);
        _writer.Write((uint)(1_000_000 / _fps)); // dwMicroSecPerFrame
        _writer.Write((uint)(_width * _height * 3));
        _writer.Write(0u);
        _writer.Write(0x10u); // AVIF_HASINDEX
        _avihFramesOffset = _stream.Position;
        _writer.Write(0u); // dwTotalFrames
        _writer.Write(0u);
        _writer.Write(1u); // dwStreams
        _writer.Write(0u);
        _writer.Write((uint)_width);
        _writer.Write((uint)_height);
        _writer.Write(0u); _writer.Write(0u); _writer.Write(0u); _writer.Write(0u);

        // LIST strl
        WriteTag("LIST");
        long strlSizePos = _stream.Position;
        _writer.Write(0u);
        WriteTag("strl");

        // strh
        WriteTag("strh");
        _writer.Write(56u);
        WriteTag("vids");
        WriteTag("MJPG");
        _writer.Write(0u);
        _writer.Write((ushort)0);
        _writer.Write((ushort)0);
        _writer.Write(0u);
        _writer.Write(1u);
        _writer.Write((uint)_fps);
        _writer.Write(0u);
        _strhLengthOffset = _stream.Position;
        _writer.Write(0u); // dwLength
        _writer.Write(0u);
        _writer.Write(0u);
        _writer.Write(0u);
        _writer.Write((short)0); _writer.Write((short)0);
        _writer.Write((short)_width); _writer.Write((short)_height);

        // strf (BITMAPINFOHEADER)
        WriteTag("strf");
        _writer.Write(40u);
        _writer.Write(40u);
        _writer.Write(_width);
        _writer.Write(_height);
        _writer.Write((ushort)1);
        _writer.Write((ushort)24);
        WriteTag("MJPG");
        _writer.Write((uint)(_width * _height * 3));
        _writer.Write(0); _writer.Write(0); _writer.Write(0u); _writer.Write(0u);

        PatchSize(strlSizePos);
        PatchSize(hdrlSizePos);

        // LIST movi
        WriteTag("LIST");
        _moviSizeOffset = _stream.Position;
        _writer.Write(0u);
        _moviListStart = _stream.Position;
        WriteTag("movi");
    }

    public void WriteJpegFrame(byte[] jpegBytes)
    {
        if (_disposed) return;
        uint offsetFromMovi = (uint)(_stream.Position - _moviListStart);
        WriteTag("00dc");
        _writer.Write((uint)jpegBytes.Length);
        _writer.Write(jpegBytes);
        if ((jpegBytes.Length & 1) == 1) _writer.Write((byte)0); // Word align

        _indexEntries.Add((offsetFromMovi, (uint)jpegBytes.Length));
        _frameCount++;
    }

    private void WriteTag(string tag) => _writer.Write(Encoding.ASCII.GetBytes(tag));

    private void PatchSize(long sizePos)
    {
        long cur = _stream.Position;
        uint len = (uint)(cur - sizePos - 4);
        _stream.Position = sizePos;
        _writer.Write(len);
        _stream.Position = cur;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        PatchSize(_moviSizeOffset);

        // idx1 chunk
        WriteTag("idx1");
        _writer.Write((uint)(_indexEntries.Count * 16));
        foreach (var (offset, len) in _indexEntries)
        {
            WriteTag("00dc");
            _writer.Write(0x10u); // AVIIF_KEYFRAME
            _writer.Write(offset);
            _writer.Write(len);
        }

        PatchSize(_riffSizeOffset);

        _stream.Position = _avihFramesOffset;
        _writer.Write((uint)_frameCount);
        _stream.Position = _strhLengthOffset;
        _writer.Write((uint)_frameCount);

        _writer.Flush();
        _writer.Dispose();
    }
}
