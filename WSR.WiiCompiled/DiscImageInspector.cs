using System.Buffers.Binary;
using WSR.WiiCompiled.Recompiler;

namespace WSR.WiiCompiled;

internal static class DiscImageInspector
{
    public static (bool IsValid, string Message) Inspect(string path)
    {
        try
        {
            using var image = DiscImageReaderFactory.Open(path);
            var extension = Path.GetExtension(path);
            if (string.Equals(extension, ".iso", StringComparison.OrdinalIgnoreCase))
            {
                if (image.DataSize < 0x1C)
                {
                    return (false, "The ISO is too small to contain a Wii disc header.");
                }

                Span<byte> magic = stackalloc byte[sizeof(uint)];
                image.ReadExactly(0x18, magic);
                if (BinaryPrimitives.ReadUInt32BigEndian(magic) != 0x5D1C9EA3)
                {
                    return (false, "The ISO does not have a Wii disc header.");
                }

                return (true, $"Wii ISO recognized: {Path.GetFileName(path)}.");
            }

            var sizeInMiB = new FileInfo(path).Length / (1024d * 1024d);
            return (true, $"WBFS image recognized: {Path.GetFileName(path)} ({sizeInMiB:N1} MiB).");
        }
        catch (IOException ex)
        {
            return (false, $"Could not read the disc image: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return (false, $"Access to the disc image was denied: {ex.Message}");
        }
        catch (NotSupportedException ex)
        {
            return (false, ex.Message);
        }
        catch (ArgumentException ex)
        {
            return (false, $"The disc image is invalid: {ex.Message}");
        }
    }
}
