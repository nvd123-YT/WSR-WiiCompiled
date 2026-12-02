namespace WSR.WiiCompiled.Recompiler;

public static class DiscImageReaderFactory
{
    public static IDiscImageReader Open(string path)
    {
        var extension = Path.GetExtension(path);
        if (string.Equals(extension, ".iso", StringComparison.OrdinalIgnoreCase))
        {
            return new IsoDiscImageReader(path);
        }

        if (string.Equals(extension, ".wbfs", StringComparison.OrdinalIgnoreCase))
        {
            return new WbfsDiscImageReader(path);
        }

        throw new NotSupportedException($"Unsupported disc image extension: {extension}");
    }
}
