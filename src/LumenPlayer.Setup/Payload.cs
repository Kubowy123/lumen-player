using System.IO.Compression;
using System.Text;

namespace LumenPlayer.Setup;

/// <summary>
/// Dane instalacyjne dołączone na końcu pliku instalatora:
/// [payload ZIP][16-bajtowa sygnatura][8-bajtowy rozmiar ZIP].
/// Dzięki temu instalator jest jednym plikiem .exe i nie rozpakowuje się do folderu tymczasowego.
/// </summary>
internal sealed class Payload : IDisposable
{
    // Keep this marker exactly synchronized with scripts/build-installer.ps1.
    // 16-byte magic + 8-byte little-endian ZIP length = 24-byte footer.
    public const string MagicText = "LUMENPAYLOAD001!";
    private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes(MagicText);
    private static readonly int FooterSize = MagicBytes.Length + sizeof(long);

    private readonly FileStream _stream;

    private Payload(FileStream stream, long offset, long length)
    {
        _stream = stream;
        Offset = offset;
        Length = length;
    }

    public long Offset { get; }
    public long Length { get; }

    public static Payload? TryOpen(out string error)
    {
        error = string.Empty;
        var executable = Environment.ProcessPath ?? Application.ExecutablePath;

        FileStream? stream = null;
        try
        {
            stream = new FileStream(
                executable,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            if (stream.Length < FooterSize)
            {
                error = SetupText.T(
                    "Plik instalatora jest niekompletny (brak danych instalacyjnych).",
                    "The installer file is incomplete (missing installation data).");
                stream.Dispose();
                return null;
            }

            stream.Seek(-FooterSize, SeekOrigin.End);
            var footer = new byte[FooterSize];
            ReadExactly(stream, footer);

            if (!footer.AsSpan(0, MagicBytes.Length).SequenceEqual(MagicBytes))
            {
                error = SetupText.T(
                    "Ten plik nie zawiera danych instalacyjnych Lumen Player. " +
                    "Użyj pełnego instalatora (LumenPlayer-Setup.exe).",
                    "This file does not contain Lumen Player installation data. " +
                    "Use the full installer (LumenPlayer-Setup.exe).");
                stream.Dispose();
                return null;
            }

            var length = BitConverter.ToInt64(footer, MagicBytes.Length);
            if (length <= 0 || length > stream.Length - FooterSize)
            {
                error = SetupText.T(
                    "Dane instalacyjne są uszkodzone (nieprawidłowy rozmiar).",
                    "The installation data is corrupted (invalid size).");
                stream.Dispose();
                return null;
            }

            return new Payload(stream, stream.Length - FooterSize - length, length);
        }
        catch (Exception ex)
        {
            stream?.Dispose();
            error = SetupText.T(
                "Nie można odczytać pliku instalatora: ",
                "Cannot read the installer file: ") + ex.Message;
            return null;
        }
    }

    public ZipArchive OpenArchive()
    {
        var bounded = new BoundedStream(_stream, Offset, Length);
        return new ZipArchive(bounded, ZipArchiveMode.Read, leaveOpen: false);
    }

    public void Dispose() => _stream.Dispose();

    private static void ReadExactly(Stream stream, byte[] buffer)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var chunk = stream.Read(buffer, read, buffer.Length - read);
            if (chunk <= 0)
            {
                throw new EndOfStreamException(SetupText.T(
                    "Nieoczekiwany koniec pliku instalatora.",
                    "Unexpected end of the installer file."));
            }

            read += chunk;
        }
    }

    /// <summary>Widok fragmentu pliku instalatora udostępniany klasie ZipArchive.</summary>
    private sealed class BoundedStream : Stream
    {
        private readonly FileStream _base;
        private readonly long _offset;
        private readonly long _length;
        private long _position;

        public BoundedStream(FileStream baseStream, long offset, long length)
        {
            _base = baseStream;
            _offset = offset;
            _length = length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => _length;

        public override long Position
        {
            get => _position;
            set => Seek(value, SeekOrigin.Begin);
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var remaining = _length - _position;
            if (remaining <= 0 || buffer.IsEmpty)
            {
                return 0;
            }

            var toRead = (int)Math.Min(buffer.Length, remaining);
            _base.Seek(_offset + _position, SeekOrigin.Begin);
            var read = _base.Read(buffer[..toRead]);
            _position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            var target = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                SeekOrigin.End => _length + offset,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };

            _position = Math.Clamp(target, 0, _length);
            return _position;
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
