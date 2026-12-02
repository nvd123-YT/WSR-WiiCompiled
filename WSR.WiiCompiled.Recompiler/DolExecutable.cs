using System.Buffers.Binary;

namespace WSR.WiiCompiled.Recompiler;

public sealed record DolSection(
    string Name,
    uint LoadAddress,
    bool IsExecutable,
    ReadOnlyMemory<byte> Contents);

public sealed class DolExecutable
{
    private const int HeaderSize = 0x100;

    private DolExecutable(
        uint entryPoint,
        uint bssAddress,
        uint bssSize,
        IReadOnlyList<DolSection> sections)
    {
        EntryPoint = entryPoint;
        BssAddress = bssAddress;
        BssSize = bssSize;
        Sections = sections;
    }

    public uint EntryPoint { get; }
    public uint BssAddress { get; }
    public uint BssSize { get; }
    public IReadOnlyList<DolSection> Sections { get; }

    public static DolExecutable Parse(ReadOnlyMemory<byte> image)
    {
        if (image.Length < HeaderSize)
        {
            throw new InvalidDataException("DOL image is shorter than its 0x100-byte header.");
        }

        var data = image.Span;
        var sections = new List<DolSection>(18);

        for (var index = 0; index < 7; index++)
        {
            AddSection(sections, image, data, $"text_{index}", index, 0x00, 0x48, 0x90, true);
        }

        for (var index = 0; index < 11; index++)
        {
            AddSection(sections, image, data, $"data_{index}", index, 0x1C, 0x64, 0xAC, false);
        }

        if (sections.Count == 0)
        {
            throw new InvalidDataException("DOL image does not contain any sections.");
        }

        var entryPoint = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(0xE0, sizeof(uint)));
        var bssAddress = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(0xD8, sizeof(uint)));
        var bssSize = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(0xDC, sizeof(uint)));
        if ((ulong)bssAddress + bssSize > (ulong)uint.MaxValue + 1)
        {
            throw new InvalidDataException("DOL BSS section exceeds the 32-bit address space.");
        }

        return new DolExecutable(entryPoint, bssAddress, bssSize, sections.AsReadOnly());
    }

    private static void AddSection(
        ICollection<DolSection> sections,
        ReadOnlyMemory<byte> image,
        ReadOnlySpan<byte> header,
        string prefix,
        int index,
        int offsetsBase,
        int addressesBase,
        int sizesBase,
        bool executable)
    {
        var fileOffset = ReadHeaderUInt32(header, offsetsBase + index * sizeof(uint));
        var loadAddress = ReadHeaderUInt32(header, addressesBase + index * sizeof(uint));
        var sectionSize = ReadHeaderUInt32(header, sizesBase + index * sizeof(uint));

        if (fileOffset == 0 && loadAddress == 0 && sectionSize == 0)
        {
            return;
        }

        if (fileOffset < 0x100 || sectionSize == 0)
        {
            throw new InvalidDataException($"DOL section {prefix}_{index} has an invalid file offset or size.");
        }

        if ((ulong)fileOffset + sectionSize > (ulong)image.Length)
        {
            throw new InvalidDataException($"DOL section {prefix}_{index} extends beyond the image.");
        }

        if ((ulong)loadAddress + sectionSize > (ulong)uint.MaxValue + 1)
        {
            throw new InvalidDataException($"DOL section {prefix}_{index} exceeds the 32-bit address space.");
        }

        var contents = image.Slice((int)fileOffset, (int)sectionSize).ToArray();
        sections.Add(new DolSection($"{prefix}_{index}", loadAddress, executable, contents));
    }

    private static uint ReadHeaderUInt32(ReadOnlySpan<byte> header, int offset) =>
        BinaryPrimitives.ReadUInt32BigEndian(header.Slice(offset, sizeof(uint)));
}
