using System.Buffers.Binary;

namespace WSR.WiiCompiled.Recompiler;

public sealed class WbfsDiscImageReader : IDiscImageReader
{
    private const int HeaderSize = 0x200;
    private const int DiscHeaderSize = 0x100;
    private const int DiscTableOffset = 0x0C;
    private const int DiscTableLength = 500;
    private const long MaximumWiiDiscSize = 0x8000L * 143432 * 2;

    private readonly FileStream _stream;
    private readonly object _readLock = new();
    private readonly ushort[] _logicalToPhysicalBlocks;
    private readonly long _wbfsSectorSize;
    private readonly long _wbfsSectorCount;

    public WbfsDiscImageReader(string path)
    {
        _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            (_logicalToPhysicalBlocks, _wbfsSectorSize, _wbfsSectorCount) = ReadHeader();
            DataSize = MaximumWiiDiscSize;
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    public long DataSize { get; }

    public void ReadExactly(long offset, Span<byte> destination)
    {
        IsoDiscImageReader.ValidateRange(offset, destination.Length, DataSize);

        while (!destination.IsEmpty)
        {
            var logicalBlock = (int)(offset / _wbfsSectorSize);
            var inBlockOffset = offset % _wbfsSectorSize;
            var bytesInBlock = (int)Math.Min(destination.Length, _wbfsSectorSize - inBlockOffset);
            var physicalBlock = _logicalToPhysicalBlocks[logicalBlock];

            if (physicalBlock == 0)
            {
                destination[..bytesInBlock].Clear();
            }
            else
            {
                var physicalOffset = checked((long)physicalBlock * _wbfsSectorSize + inBlockOffset);
                IsoDiscImageReader.ValidateRange(physicalOffset, bytesInBlock, _stream.Length);
                lock (_readLock)
                {
                    _stream.Position = physicalOffset;
                    _stream.ReadExactly(destination[..bytesInBlock]);
                }
            }

            offset += bytesInBlock;
            destination = destination[bytesInBlock..];
        }
    }

    public void Dispose() => _stream.Dispose();

    private (ushort[] Mapping, long SectorSize, long SectorCount) ReadHeader()
    {
        if (_stream.Length < HeaderSize)
        {
            throw new InvalidDataException("WBFS image is shorter than its header.");
        }

        Span<byte> header = stackalloc byte[HeaderSize];
        _stream.ReadExactly(header);
        if (!header[..4].SequenceEqual("WBFS"u8))
        {
            throw new InvalidDataException("The file does not have a WBFS signature.");
        }

        var hdSectorCount = BinaryPrimitives.ReadUInt32BigEndian(header[4..8]);
        var hdSectorShift = header[8];
        var wbfsSectorShift = header[9];
        if (hdSectorShift is < 9 or > 30 || wbfsSectorShift is < 15 or > 30)
        {
            throw new InvalidDataException("WBFS sector sizes are outside the supported range.");
        }

        var hdSectorSize = 1L << hdSectorShift;
        var wbfsSectorSize = 1L << wbfsSectorShift;
        var declaredFileSize = checked((long)hdSectorCount * hdSectorSize);
        if (declaredFileSize != _stream.Length)
        {
            throw new InvalidDataException("WBFS file size does not match its header; split WBFS files are not supported.");
        }

        var wbfsSectorCount = _stream.Length / wbfsSectorSize;
        var blocksPerDisc = (MaximumWiiDiscSize + wbfsSectorSize - 1) / wbfsSectorSize;
        var discInfoBytes = DiscHeaderSize + blocksPerDisc * sizeof(ushort);
        var discInfoSize = AlignUp(discInfoBytes, hdSectorSize);
        var discSlot = FindDiscSlot(header.Slice(DiscTableOffset, DiscTableLength));
        var discInfoOffset = checked(hdSectorSize + discSlot * discInfoSize);
        var mappingOffset = checked(discInfoOffset + DiscHeaderSize);
        var mappingBytesLength = checked((int)(blocksPerDisc * sizeof(ushort)));
        IsoDiscImageReader.ValidateRange(mappingOffset, mappingBytesLength, _stream.Length);

        var mappingBytes = new byte[mappingBytesLength];
        _stream.Position = mappingOffset;
        _stream.ReadExactly(mappingBytes);
        var mapping = new ushort[(int)blocksPerDisc];
        for (var index = 0; index < mapping.Length; index++)
        {
            mapping[index] = BinaryPrimitives.ReadUInt16BigEndian(
                mappingBytes.AsSpan(index * sizeof(ushort), sizeof(ushort)));
            if (mapping[index] >= wbfsSectorCount && mapping[index] != 0)
            {
                throw new InvalidDataException($"WBFS block map entry {index} points outside the image.");
            }
        }

        return (mapping, wbfsSectorSize, wbfsSectorCount);
    }

    private static int FindDiscSlot(ReadOnlySpan<byte> table)
    {
        for (var index = 0; index < table.Length; index++)
        {
            if (table[index] != 0)
            {
                return index;
            }
        }

        throw new InvalidDataException("WBFS image does not contain a disc entry.");
    }

    private static long AlignUp(long value, long alignment) =>
        checked((value + alignment - 1) / alignment * alignment);
}
