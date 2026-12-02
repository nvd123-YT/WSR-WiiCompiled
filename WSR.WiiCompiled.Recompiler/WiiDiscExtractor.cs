using System.Buffers.Binary;
using System.Security.Cryptography;

namespace WSR.WiiCompiled.Recompiler;

public static class WiiDiscExtractor
{
    private const long PartitionTableOffset = 0x40000;
    private const int PartitionTableGroups = 4;
    private const int PartitionEntrySize = 8;
    private const int PartitionHeaderSize = 0x2C0;
    private const int TicketSize = 0x2A4;
    private const int TicketTitleKeyOffset = 0x1BF;
    private const int TicketTitleIdOffset = 0x1DC;
    private const int TicketCommonKeyIndexOffset = 0x1F1;
    private const int PartitionDataOffsetField = 0x2B8;
    private const int PartitionDataSizeField = 0x2BC;
    private const int DecryptedPartitionHeaderSize = 0x8000;
    private const int EncryptedClusterSize = 0x8000;
    private const int EncryptedClusterHeaderSize = 0x400;
    private const int DecryptedClusterDataSize = EncryptedClusterSize - EncryptedClusterHeaderSize;

    public static DolExecutable ExtractMainDol(IDiscImageReader disc, WiiKeySet? keySet = null)
    {
        ArgumentNullException.ThrowIfNull(disc);
        var partitionOffset = FindGamePartition(disc);
        Span<byte> partitionHeader = stackalloc byte[PartitionHeaderSize];
        disc.ReadExactly(partitionOffset, partitionHeader);

        var dataOffset = ReadUInt32(partitionHeader, PartitionDataOffsetField) * 4L;
        var encryptedDataSize = ReadUInt32(partitionHeader, PartitionDataSizeField) * 4L;
        if (dataOffset < DecryptedPartitionHeaderSize || encryptedDataSize == 0)
        {
            throw new InvalidDataException("Game partition has invalid data bounds.");
        }

        var rawDataOffset = checked(partitionOffset + dataOffset);
        var discHeader = new byte[0x100];
        disc.ReadExactly(0, discHeader);
        var isUnencrypted = discHeader[0x61] != 0;

        using IPartitionReader partition = isUnencrypted
            ? new PlainPartitionReader(disc, rawDataOffset, encryptedDataSize)
            : CreateEncryptedPartitionReader(disc, partitionOffset, rawDataOffset, encryptedDataSize, keySet);

        Span<byte> dolPointerBytes = stackalloc byte[sizeof(uint)];
        partition.ReadExactly(0x420, dolPointerBytes);
        var dolOffset = checked((long)ReadUInt32(dolPointerBytes, 0) * 4);
        Span<byte> dolHeader = stackalloc byte[0x100];
        partition.ReadExactly(dolOffset, dolHeader);

        var dolSize = GetDolFileSize(dolHeader);
        var dolImage = new byte[dolSize];
        partition.ReadExactly(dolOffset, dolImage);
        return DolExecutable.Parse(dolImage);
    }

    private static long FindGamePartition(IDiscImageReader disc)
    {
        Span<byte> groupHeader = stackalloc byte[PartitionTableGroups * 8];
        disc.ReadExactly(PartitionTableOffset, groupHeader);

        for (var group = 0; group < PartitionTableGroups; group++)
        {
            var groupOffset = group * 8;
            var count = ReadUInt32(groupHeader, groupOffset);
            var tableOffset = checked((long)ReadUInt32(groupHeader, groupOffset + 4) * 4);
            if (count == 0)
            {
                continue;
            }

            if (count > 4096)
            {
                throw new InvalidDataException("Disc partition table contains an unreasonable number of entries.");
            }

            var tableLength = checked((int)count * PartitionEntrySize);
            var entries = new byte[tableLength];
            disc.ReadExactly(tableOffset, entries);

            for (var index = 0; index < count; index++)
            {
                var entryOffset = checked((int)index * PartitionEntrySize);
                var partitionOffset = checked((long)ReadUInt32(entries, entryOffset) * 4);
                var partitionType = ReadUInt32(entries, entryOffset + 4);
                if (partitionType == 0)
                {
                    return partitionOffset;
                }
            }
        }

        throw new InvalidDataException("Disc image contains no game data partition.");
    }

    private static EncryptedPartitionReader CreateEncryptedPartitionReader(
        IDiscImageReader disc,
        long partitionOffset,
        long rawDataOffset,
        long encryptedDataSize,
        WiiKeySet? keySet)
    {
        if (keySet is null)
        {
            throw new InvalidDataException("Encrypted Wii partitions require a local common-key file.");
        }

        Span<byte> ticket = stackalloc byte[TicketSize];
        disc.ReadExactly(partitionOffset, ticket);
        var commonKeyIndex = ticket[TicketCommonKeyIndexOffset];
        var commonKey = keySet.GetCommonKey(commonKeyIndex);
        Span<byte> titleKeyIv = stackalloc byte[16];
        titleKeyIv.Clear();
        ticket.Slice(TicketTitleIdOffset, 8).CopyTo(titleKeyIv);

        using var aes = Aes.Create();
        aes.Key = commonKey;
        var titleKey = aes.DecryptCbc(
            ticket.Slice(TicketTitleKeyOffset, 16),
            titleKeyIv,
            PaddingMode.None);

        return new EncryptedPartitionReader(disc, rawDataOffset, encryptedDataSize, titleKey);
    }

    private static int GetDolFileSize(ReadOnlySpan<byte> header)
    {
        var requiredSize = 0x100L;
        for (var index = 0; index < 18; index++)
        {
            var offsetsBase = index < 7 ? 0x00 : 0x1C;
            var sizesBase = index < 7 ? 0x90 : 0xAC;
            var sectionIndex = index < 7 ? index : index - 7;
            var fileOffset = ReadUInt32(header, offsetsBase + sectionIndex * sizeof(uint));
            var sectionSize = ReadUInt32(header, sizesBase + sectionIndex * sizeof(uint));

            if (fileOffset == 0 && sectionSize == 0)
            {
                continue;
            }

            if (fileOffset < 0x100 || sectionSize == 0)
            {
                throw new InvalidDataException("Main DOL contains an invalid section.");
            }

            requiredSize = Math.Max(requiredSize, checked((long)fileOffset + sectionSize));
        }

        if (requiredSize > int.MaxValue)
        {
            throw new InvalidDataException("Main DOL is too large to load.");
        }

        return (int)requiredSize;
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, sizeof(uint)));

    private interface IPartitionReader : IDisposable
    {
        long DataSize { get; }
        void ReadExactly(long offset, Span<byte> destination);
    }

    private sealed class PlainPartitionReader : IPartitionReader
    {
        private readonly IDiscImageReader _disc;
        private readonly long _rawDataOffset;

        public PlainPartitionReader(IDiscImageReader disc, long rawDataOffset, long size)
        {
            _disc = disc;
            _rawDataOffset = rawDataOffset;
            DataSize = size;
        }

        public long DataSize { get; }

        public void ReadExactly(long offset, Span<byte> destination)
        {
            IsoDiscImageReader.ValidateRange(offset, destination.Length, DataSize);
            _disc.ReadExactly(checked(_rawDataOffset + offset), destination);
        }

        public void Dispose()
        {
        }
    }

    private sealed class EncryptedPartitionReader : IPartitionReader
    {
        private readonly IDiscImageReader _disc;
        private readonly long _rawDataOffset;
        private readonly byte[] _titleKey;
        private readonly object _readLock = new();
        private byte[]? _cachedCluster;
        private long _cachedClusterIndex = -1;

        public EncryptedPartitionReader(
            IDiscImageReader disc,
            long rawDataOffset,
            long encryptedDataSize,
            byte[] titleKey)
        {
            if (encryptedDataSize % EncryptedClusterSize != 0)
            {
                throw new InvalidDataException("Encrypted partition data is not aligned to Wii cluster size.");
            }

            _disc = disc;
            _rawDataOffset = rawDataOffset;
            _titleKey = titleKey;
            DataSize = encryptedDataSize / EncryptedClusterSize * DecryptedClusterDataSize;
        }

        public long DataSize { get; }

        public void ReadExactly(long offset, Span<byte> destination)
        {
            IsoDiscImageReader.ValidateRange(offset, destination.Length, DataSize);
            lock (_readLock)
            {
                while (!destination.IsEmpty)
                {
                    var clusterIndex = offset / DecryptedClusterDataSize;
                    var inClusterOffset = (int)(offset % DecryptedClusterDataSize);
                    var bytesToCopy = Math.Min(destination.Length, DecryptedClusterDataSize - inClusterOffset);
                    EnsureClusterLoaded(clusterIndex);
                    _cachedCluster!.AsSpan(EncryptedClusterHeaderSize + inClusterOffset, bytesToCopy)
                        .CopyTo(destination);
                    destination = destination[bytesToCopy..];
                    offset += bytesToCopy;
                }
            }
        }

        public void Dispose()
        {
            CryptographicOperations.ZeroMemory(_titleKey);
            if (_cachedCluster is not null)
            {
                CryptographicOperations.ZeroMemory(_cachedCluster);
            }
        }

        private void EnsureClusterLoaded(long clusterIndex)
        {
            if (_cachedClusterIndex == clusterIndex)
            {
                return;
            }

            var rawCluster = new byte[EncryptedClusterSize];
            var rawOffset = checked(_rawDataOffset + clusterIndex * EncryptedClusterSize);
            _disc.ReadExactly(rawOffset, rawCluster);

            using var aes = Aes.Create();
            aes.Key = _titleKey;
            Span<byte> zeroIv = stackalloc byte[16];
            zeroIv.Clear();
            var decryptedHeader = aes.DecryptCbc(
                rawCluster.AsSpan(0, EncryptedClusterHeaderSize),
                zeroIv,
                PaddingMode.None);
            var dataIv = rawCluster.AsSpan(0x3D0, 16).ToArray();
            var decryptedData = aes.DecryptCbc(
                rawCluster.AsSpan(EncryptedClusterHeaderSize),
                dataIv,
                PaddingMode.None);
            VerifyClusterHashes(decryptedHeader, decryptedData);

            var decryptedCluster = new byte[EncryptedClusterSize];
            decryptedHeader.CopyTo(decryptedCluster, 0);
            decryptedData.CopyTo(decryptedCluster, EncryptedClusterHeaderSize);

            if (_cachedCluster is not null)
            {
                CryptographicOperations.ZeroMemory(_cachedCluster);
            }

            _cachedCluster = decryptedCluster;
            _cachedClusterIndex = clusterIndex;
        }

        private static void VerifyClusterHashes(byte[] decryptedHeader, byte[] decryptedData)
        {
            const int hashSize = 20;
            const int blockSize = 0x400;
            for (var blockIndex = 0; blockIndex < DecryptedClusterDataSize / blockSize; blockIndex++)
            {
                var expectedHash = decryptedHeader.AsSpan(blockIndex * hashSize, hashSize);
                var actualHash = SHA1.HashData(decryptedData.AsSpan(blockIndex * blockSize, blockSize));
                if (!CryptographicOperations.FixedTimeEquals(expectedHash, actualHash))
                {
                    throw new InvalidDataException(
                        $"Wii partition cluster {blockIndex} failed its SHA-1 integrity check.");
                }
            }
        }
    }
}
