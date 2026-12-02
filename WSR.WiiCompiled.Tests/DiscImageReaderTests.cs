using System.Buffers.Binary;
using WSR.WiiCompiled.Recompiler;
using Xunit;

namespace WSR.WiiCompiled.Tests;

public sealed class DiscImageReaderTests
{
    [Fact]
    public void IsoReaderReadsRawBytesAndRejectsOutOfRangeReads()
    {
        var (directory, path) = CreateTemporaryFile("image.iso", [1, 2, 3, 4]);
        try
        {
            using var reader = new IsoDiscImageReader(path);
            Span<byte> data = stackalloc byte[2];

            reader.ReadExactly(1, data);

            Assert.Equal(new byte[] { 2, 3 }, data.ToArray());
            Assert.Throws<ArgumentOutOfRangeException>(() => reader.ReadExactly(3, new byte[2]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void WbfsReaderMapsDiscBlocksAndReturnsZerosForUnallocatedBlocks()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"wsr-wbfs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "image.wbfs");
        try
        {
            CreateWbfsImage(path);
            using var reader = new WbfsDiscImageReader(path);
            Span<byte> allocated = stackalloc byte[4];
            Span<byte> unallocated = stackalloc byte[4];

            reader.ReadExactly(0, allocated);
            reader.ReadExactly(1L << 21, unallocated);

            Assert.Equal(new byte[] { 0x12, 0x34, 0x56, 0x78 }, allocated.ToArray());
            Assert.Equal(new byte[4], unallocated.ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static (string Directory, string Path) CreateTemporaryFile(string name, byte[] contents)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"wsr-image-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name);
        File.WriteAllBytes(path, contents);
        return (directory, path);
    }

    private static void CreateWbfsImage(string path)
    {
        const int hdSectorShift = 9;
        const int wbfsSectorShift = 21;
        const int hdSectorSize = 1 << hdSectorShift;
        const int wbfsSectorSize = 1 << wbfsSectorShift;
        const int imageSize = wbfsSectorSize * 2;
        const int discHeaderSize = 0x100;

        var header = new byte[0x200];
        "WBFS"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), imageSize / hdSectorSize);
        header[8] = hdSectorShift;
        header[9] = wbfsSectorShift;
        header[0x0C] = 1;

        var maximumDiscSize = 0x8000L * 143432 * 2;
        var blocksPerDisc = (maximumDiscSize + wbfsSectorSize - 1) / wbfsSectorSize;
        var mappingOffset = hdSectorSize + discHeaderSize;
        var mapping = new byte[checked((int)(blocksPerDisc * sizeof(ushort)))];
        BinaryPrimitives.WriteUInt16BigEndian(mapping, 1);

        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.SetLength(imageSize);
        stream.Position = 0;
        stream.Write(header);
        stream.Position = mappingOffset;
        stream.Write(mapping);
        stream.Position = wbfsSectorSize;
        stream.Write([0x12, 0x34, 0x56, 0x78]);
    }
}
