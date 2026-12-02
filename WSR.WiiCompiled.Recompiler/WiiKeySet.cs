using System.Security.Cryptography;
using System.Text.Json;

namespace WSR.WiiCompiled.Recompiler;

public sealed class WiiKeySet : IDisposable
{
    private readonly IReadOnlyDictionary<byte, byte[]> _commonKeys;
    private bool _disposed;

    private WiiKeySet(IReadOnlyDictionary<byte, byte[]> commonKeys)
    {
        _commonKeys = commonKeys;
    }

    public static WiiKeySet Load(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllBytes(path));
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Key file is not valid JSON.", ex);
        }

        using (document)
        {
            return ParseCommonKeys(document.RootElement);
        }
    }

    private static WiiKeySet ParseCommonKeys(JsonElement root)
    {
        if (!root.TryGetProperty("commonKeys", out var commonKeysElement) ||
            commonKeysElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Key file must contain a 'commonKeys' object.");
        }

        var commonKeys = new Dictionary<byte, byte[]>();
        foreach (var property in commonKeysElement.EnumerateObject())
        {
            if (!byte.TryParse(property.Name, out var index) ||
                property.Value.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException("Common key entries must use numeric indexes and hexadecimal strings.");
            }

            byte[] key;
            try
            {
                key = Convert.FromHexString(property.Value.GetString()!);
            }
            catch (FormatException ex)
            {
                throw new InvalidDataException($"Common key {index} is not valid hexadecimal.", ex);
            }

            if (key.Length != 16)
            {
                throw new InvalidDataException($"Common key {index} must be exactly 16 bytes.");
            }

            if (!commonKeys.TryAdd(index, key))
            {
                throw new InvalidDataException($"Common key index {index} is duplicated.");
            }
        }

        if (commonKeys.Count == 0)
        {
            throw new InvalidDataException("Key file does not contain any common keys.");
        }

        return new WiiKeySet(commonKeys);
    }

    internal byte[] GetCommonKey(byte index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_commonKeys.TryGetValue(index, out var key))
        {
            throw new InvalidDataException($"The key file does not contain common key index {index}.");
        }

        return key;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        foreach (var key in _commonKeys.Values)
        {
            CryptographicOperations.ZeroMemory(key);
        }

        _disposed = true;
    }
}
