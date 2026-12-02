namespace WSR.WiiCompiled.Recompiler;

public interface IDiscImageReader : IDisposable
{
    long DataSize { get; }
    void ReadExactly(long offset, Span<byte> destination);
}
