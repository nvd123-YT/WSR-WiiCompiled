namespace WSR.WiiCompiled.Recompiler;

public sealed class IsoDiscImageReader : IDiscImageReader
{
    private readonly FileStream _stream;
    private readonly object _readLock = new();

    public IsoDiscImageReader(string path)
    {
        _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        DataSize = _stream.Length;
    }

    public long DataSize { get; }

    public void ReadExactly(long offset, Span<byte> destination)
    {
        ValidateRange(offset, destination.Length, DataSize);
        lock (_readLock)
        {
            _stream.Position = offset;
            _stream.ReadExactly(destination);
        }
    }

    public void Dispose() => _stream.Dispose();

    internal static void ValidateRange(long offset, int length, long limit)
    {
        if (offset < 0 || length < 0 || offset > limit || length > limit - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "Read exceeds the disc image bounds.");
        }
    }
}
