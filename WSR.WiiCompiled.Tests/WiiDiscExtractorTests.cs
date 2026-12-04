using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using WSR.WiiCompiled.Recompiler;
using Xunit;

namespace WSR.WiiCompiled.Tests;

public sealed class WiiDiscExtractorTests
{
    [Fact]
    public void ExtractsMainDolFromEncryptedIsoUsingLocalKeyFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"wsr-extract-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var isoPath = Path.Combine(directory, "synthetic.iso");
        var keyPath = Path.Combine(directory, "keys.json");
        try
        {
            var commonKey = Enumerable.Range(0, 16).Select(value => (byte)value).ToArray();
            CreateEncryptedIso(isoPath, commonKey);
            File.WriteAllText(keyPath, JsonSerializer.Serialize(new
            {
                commonKeys = new Dictionary<string, string>
                {
                    ["0"] = Convert.ToHexString(commonKey)
                }
            }));

            using var disc = new IsoDiscImageReader(isoPath);
            using var keySet = WiiKeySet.Load(keyPath);
            var executable = WiiDiscExtractor.ExtractMainDol(disc, keySet);

            Assert.Equal(0x80003100u, executable.EntryPoint);
            Assert.Single(executable.Sections);
            Assert.Equal(
                0x38600001u,
                BinaryPrimitives.ReadUInt32BigEndian(executable.Sections[0].Contents.Span));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ExtractsMainDolUsingRawSixteenByteCommonKeyFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"wsr-extract-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var isoPath = Path.Combine(directory, "synthetic.iso");
        var keyPath = Path.Combine(directory, "common-key");
        try
        {
            var commonKey = Enumerable.Range(0, 16).Select(value => (byte)value).ToArray();
            CreateEncryptedIso(isoPath, commonKey);
            File.WriteAllBytes(keyPath, commonKey);

            using var disc = new IsoDiscImageReader(isoPath);
            using var keySet = WiiKeySet.Load(keyPath);
            var executable = WiiDiscExtractor.ExtractMainDol(disc, keySet);

            Assert.Equal(0x80003100u, executable.EntryPoint);
            Assert.Single(executable.Sections);
            Assert.Equal(
                0x38600001u,
                BinaryPrimitives.ReadUInt32BigEndian(executable.Sections[0].Contents.Span));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void CreateEncryptedIso(string path, byte[] commonKey)
    {
        const int partitionOffset = 0x50000;
        const int partitionDataOffset = 0x20000;
        const int dataClusterSize = 0x8000;
        const int dataSize = 0x7C00;
        const int dolOffset = 0x800;
        const int imageSize = partitionOffset + partitionDataOffset + dataClusterSize;

        var image = new byte[imageSize];
        WriteUInt32(image, 0x40000, 1);
        WriteUInt32(image, 0x40004, 0x10008);
        WriteUInt32(image, 0x40020, partitionOffset / 4);
        WriteUInt32(image, 0x40024, 0);

        var titleId = new byte[] { 0, 0, 0, 1, 0, 0, 0, 2 };
        var titleKey = Enumerable.Range(0x10, 16).Select(value => (byte)value).ToArray();
        var ticketOffset = partitionOffset;
        titleId.CopyTo(image, ticketOffset + 0x1DC);
        image[ticketOffset + 0x1F1] = 0;
        Span<byte> titleKeyIv = stackalloc byte[16];
        titleKeyIv.Clear();
        titleId.CopyTo(titleKeyIv);
        using (var aes = Aes.Create())
        {
            aes.Key = commonKey;
            aes.EncryptCbc(titleKey, titleKeyIv, PaddingMode.None)
                .CopyTo(image, ticketOffset + 0x1BF);
        }

        WriteUInt32(image, partitionOffset + 0x2B8, partitionDataOffset / 4);
        WriteUInt32(image, partitionOffset + 0x2BC, dataClusterSize / 4);

        var plainData = new byte[dataSize];
        WriteUInt32(plainData, 0x420, dolOffset / 4);
        WriteUInt32(plainData, dolOffset + 0x00, 0x100);
        WriteUInt32(plainData, dolOffset + 0x48, 0x80003100);
        WriteUInt32(plainData, dolOffset + 0x90, 4);
        WriteUInt32(plainData, dolOffset + 0xE0, 0x80003100);
        WriteUInt32(plainData, dolOffset + 0x100, 0x38600001);

        var plainHeader = new byte[0x400];
        for (var blockIndex = 0; blockIndex < dataSize / 0x400; blockIndex++)
        {
            var hash = SHA1.HashData(plainData.AsSpan(blockIndex * 0x400, 0x400));
            hash.CopyTo(plainHeader, blockIndex * 20);
        }

        byte[] encryptedHeader = [];
        byte[] encryptedData;
        using (var aes = Aes.Create())
        {
            aes.Key = titleKey;
            encryptedHeader = aes.EncryptCbc(plainHeader, new byte[16], PaddingMode.None);
            var dataIv = encryptedHeader.AsSpan(0x3D0, 16).ToArray();
            encryptedData = aes.EncryptCbc(plainData, dataIv, PaddingMode.None);
        }

        var rawClusterOffset = partitionOffset + partitionDataOffset;
        encryptedHeader.CopyTo(image, rawClusterOffset);
        encryptedData.CopyTo(image, rawClusterOffset + encryptedHeader.Length);
        File.WriteAllBytes(path, image);
        CryptographicOperations.ZeroMemory(titleKey);
    }

    private static void WriteUInt32(byte[] destination, int offset, int value) =>
        BinaryPrimitives.WriteUInt32BigEndian(destination.AsSpan(offset), checked((uint)value));

    private static void WriteUInt32(byte[] destination, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32BigEndian(destination.AsSpan(offset), value);
}
