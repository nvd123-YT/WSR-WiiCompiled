namespace WSR.WiiCompiled;

internal enum GraphicsApi
{
    Vulkan,
    OpenGL
}

internal static class GraphicsApiPreference
{
    private static readonly string PreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WSR-WiiCompiled",
        "graphics-api");

    public static GraphicsApi Load()
    {
        string value;
        try
        {
            value = File.ReadAllText(PreferencePath).Trim();
        }
        catch (FileNotFoundException)
        {
            return GraphicsApi.Vulkan;
        }
        catch (DirectoryNotFoundException)
        {
            return GraphicsApi.Vulkan;
        }

        if (Enum.TryParse<GraphicsApi>(value, ignoreCase: true, out var api) &&
            Enum.IsDefined(api))
        {
            return api;
        }

        throw new InvalidDataException($"The saved graphics API preference is invalid: {PreferencePath}");
    }

    public static void Save(GraphicsApi api)
    {
        var directory = Path.GetDirectoryName(PreferencePath)
            ?? throw new InvalidOperationException("The graphics API preference path has no parent directory.");

        Directory.CreateDirectory(directory);
        File.WriteAllText(PreferencePath, api.ToString());
    }
}
