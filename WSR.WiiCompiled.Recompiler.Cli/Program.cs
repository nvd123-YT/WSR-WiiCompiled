using System.Text;
using System.Security.Cryptography;
using WSR.WiiCompiled.Recompiler;

if (args.Length is not 2 and not 4 || (args.Length == 4 && args[2] != "--keys"))
{
    Console.Error.WriteLine(
        "Usage: WSR.WiiCompiled.Recompiler.Cli <input.dol|input.iso|input.wbfs> <output.cpp> [--keys <keys.json>]");
    return 2;
}

try
{
    using var keySet = args.Length == 4 ? WiiKeySet.Load(args[3]) : null;
    DolExecutable executable;
    var extension = Path.GetExtension(args[0]);
    if (string.Equals(extension, ".dol", StringComparison.OrdinalIgnoreCase))
    {
        executable = DolExecutable.Parse(File.ReadAllBytes(args[0]));
    }
    else
    {
        using var disc = DiscImageReaderFactory.Open(args[0]);
        executable = WiiDiscExtractor.ExtractMainDol(disc, keySet);
    }

    var source = new PowerPcCppRecompiler().Compile(executable);
    var outputPath = Path.GetFullPath(args[1]);
    var outputDirectory = Path.GetDirectoryName(outputPath)
        ?? throw new ArgumentException("Output path must include a directory.");
    File.WriteAllText(outputPath, source, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    File.Copy(
        Path.Combine(AppContext.BaseDirectory, "wsr_wii_runtime.hpp"),
        Path.Combine(outputDirectory, "wsr_wii_runtime.hpp"),
        overwrite: true);
    File.Copy(
        Path.Combine(AppContext.BaseDirectory, "wsr_wii_runtime.cpp"),
        Path.Combine(outputDirectory, "wsr_wii_runtime.cpp"),
        overwrite: true);
    Console.WriteLine($"Generated C++ source and Wii runtime files in {outputDirectory}");
    return 0;
}
catch (Exception ex) when (
    ex is IOException or
    UnauthorizedAccessException or
    NotSupportedException or
    ArgumentException or
    CryptographicException)
{
    Console.Error.WriteLine($"Recompilation failed: {ex.Message}");
    return 1;
}
