using System.Text;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Globalization;
using WSR.WiiCompiled.Recompiler;

var hasKeys = args.Length == 4 && args[2] == "--keys" ||
              args.Length == 5 && args[2] == "--keys" && args[4] == "--native";
var buildNative = args.Length == 3 && args[2] == "--native" ||
                  args.Length == 5 && args[4] == "--native";
if (args.Length != 2 && !hasKeys && !buildNative)
{
    Console.Error.WriteLine(
        "Usage: WSR.WiiCompiled.Recompiler.Cli <input.dol|input.iso|input.wbfs> <output.cpp> [--keys <key-file>] [--native]");
    return 2;
}

try
{
    Console.WriteLine("Loading disc image and extracting the main executable...");
    Console.Out.Flush();
    using var keySet = hasKeys ? WiiKeySet.Load(args[3]) : null;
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

    Console.WriteLine(
        $"Executable loaded: {executable.Sections.Count(section => section.IsExecutable)} text sections.");
    Console.Out.Flush();
    var source = new PowerPcCppRecompiler().Compile(
        executable,
        message =>
        {
            Console.WriteLine(message);
            Console.Out.Flush();
        });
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

    if (buildNative)
    {
        var sections = SplitNativeCompilationUnits(outputPath, outputDirectory);
        Console.WriteLine(
            $"Split generated PPC code into {sections.Sum(section => section.ChunkFunctions.Count)} C++ translation units.");
        BuildNativeProject(outputDirectory);
        Console.WriteLine($"Built native executable in {Path.Combine(outputDirectory, "native-build")}");
    }

    return 0;
}
catch (Exception ex) when (
    ex is IOException or
    InvalidDataException or
    UnauthorizedAccessException or
    NotSupportedException or
    ArgumentException or
    CryptographicException or
    InvalidOperationException or
    System.ComponentModel.Win32Exception)
{
    Console.Error.WriteLine($"Recompilation failed: {ex.Message}");
    return 1;
}

static void BuildNativeProject(string directory)
{
    var runner = $$"""
        #include "recompiled.hpp"

        #include <cstdint>
        #include <fstream>
        #include <iomanip>
        #include <iostream>
        #include <limits>
        #include <stdexcept>
        #include <string>

        namespace
        {
        void WriteU16(std::ostream& output, std::uint16_t value)
        {
          output.put(static_cast<char>(value));
          output.put(static_cast<char>(value >> 8));
        }

        void WriteU32(std::ostream& output, std::uint32_t value)
        {
          output.put(static_cast<char>(value));
          output.put(static_cast<char>(value >> 8));
          output.put(static_cast<char>(value >> 16));
          output.put(static_cast<char>(value >> 24));
        }

        void SaveBitmap(const std::string& path, const wsr::runtime::VideoFrame& frame)
        {
          if (frame.rgba.size() != static_cast<std::size_t>(frame.width) * frame.height * 4)
            throw std::runtime_error("VI returned an invalid frame buffer.");

          const std::uint64_t imageSize = static_cast<std::uint64_t>(frame.width) * frame.height * 4;
          if (imageSize > std::numeric_limits<std::uint32_t>::max() - 54u)
            throw std::runtime_error("VI frame is too large for a BMP file.");

          std::ofstream output(path, std::ios::binary);
          if (!output)
            throw std::runtime_error("Could not create the frame output file.");

          output.put('B');
          output.put('M');
          WriteU32(output, static_cast<std::uint32_t>(imageSize + 54));
          WriteU32(output, 0);
          WriteU32(output, 54);
          WriteU32(output, 40);
          WriteU32(output, frame.width);
          WriteU32(output, frame.height);
          WriteU16(output, 1);
          WriteU16(output, 32);
          WriteU32(output, 0);
          WriteU32(output, static_cast<std::uint32_t>(imageSize));
          WriteU32(output, 2835);
          WriteU32(output, 2835);
          WriteU32(output, 0);
          WriteU32(output, 0);

          for (std::uint32_t y = frame.height; y-- > 0;)
          {
            for (std::uint32_t x = 0; x < frame.width; ++x)
            {
              const auto pixel = (static_cast<std::size_t>(y) * frame.width + x) * 4;
              output.put(static_cast<char>(frame.rgba[pixel + 2]));
              output.put(static_cast<char>(frame.rgba[pixel + 1]));
              output.put(static_cast<char>(frame.rgba[pixel]));
              output.put(static_cast<char>(frame.rgba[pixel + 3]));
            }
          }

          if (!output)
            throw std::runtime_error("Failed while writing the frame output file.");
        }
        }

        int main(int argc, char** argv)
        {
          try
          {
            const auto instructionBudget = argc > 1 ? std::stoull(argv[1]) : 1000000u;
            const std::string framePath = argc > 2 ? argv[2] : "frame.bmp";
            wsr_recomp::State state{};
            wsr_recomp::load_image(state);
            std::uint64_t executed = 0;
            while (executed < instructionBudget)
            {
              const auto remaining = instructionBudget - executed;
              const auto chunk = remaining < 1000000u ? remaining : 1000000u;
              const auto chunkExecuted = wsr_recomp::run(state, chunk);
              executed += chunkExecuted;
              if (chunkExecuted == 0)
                break;
              std::cout << "Running native preview: " << executed << " / "
                        << instructionBudget << " instructions.\n" << std::flush;
            }
            const auto frame = state.runtime.Video().CaptureFrame();
            if (frame.rgba.empty())
            {
              std::cout << "Executed " << executed << " instructions; "
                        << (state.halted ? "PowerPC halted" : "instruction budget reached")
                        << " at PowerPC PC 0x" << std::hex << std::uppercase << std::setw(8)
                        << std::setfill('0') << state.pc
                        << "; VI output is not enabled yet.\n";
              return 0;
            }

            SaveBitmap(framePath, frame);
            std::cout << "Executed " << executed << " instructions; saved " << framePath << ".\n";
            return 0;
          }
          catch (const std::exception& exception)
          {
            std::cerr << "Native Wii execution failed: " << exception.what() << "\n";
            return 1;
          }
        }
        """;
    var cmake = """
        cmake_minimum_required(VERSION 3.20)
        project(WSRRecompiledGame LANGUAGES CXX)
        file(GLOB RECOMPILED_TEXT_SOURCES CONFIGURE_DEPENDS "recompiled_text_*.cpp")
        add_executable(wsr_recompiled
            runner.cpp
            recompiled_dispatch.cpp
            recompiled_loader.cpp
            wsr_wii_runtime.cpp
            ${RECOMPILED_TEXT_SOURCES})
        target_compile_features(wsr_recompiled PRIVATE cxx_std_17)
        """;

    File.WriteAllText(Path.Combine(directory, "runner.cpp"), runner, new UTF8Encoding(false));
    File.WriteAllText(Path.Combine(directory, "CMakeLists.txt"), cmake, new UTF8Encoding(false));
    var buildDirectory = Path.Combine(directory, "native-build");
    Console.WriteLine("Configuring native CMake project...");
    Console.Out.Flush();
    RunCommand("cmake", directory, "-S", directory, "-B", buildDirectory);
    Console.WriteLine("Building native executable...");
    Console.Out.Flush();
    RunCommand("cmake", directory, "--build", buildDirectory, "--config", "Release", "--parallel", "1");
}

static List<CompiledSection> SplitNativeCompilationUnits(string sourcePath, string directory)
{
    const int instructionsPerTranslationUnit = 32768;
    using var source = new StreamReader(sourcePath);
    string? currentLine;
    using (var header = CreateWriter(Path.Combine(directory, "recompiled.hpp")))
    {
        while ((currentLine = source.ReadLine()) is not null &&
               !currentLine.StartsWith("// WSR_SECTION_BEGIN ", StringComparison.Ordinal))
        {
            header.WriteLine(InlineSharedFunction(currentLine));
        }

        if (currentLine is null)
        {
            throw new InvalidDataException("Generated source is missing its PPC section markers.");
        }

        header.WriteLine("void load_image(State& state);");
        header.WriteLine("std::uint64_t run(State& state, std::uint64_t budget);");
        header.WriteLine("} // namespace wsr_recomp");
    }

    var sections = new List<CompiledSection>();
    while (currentLine is not null)
    {
        if (currentLine.StartsWith("// WSR_SECTION_BEGIN ", StringComparison.Ordinal))
        {
            var marker = currentLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (marker.Length != 5 ||
                !uint.TryParse(marker[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address) ||
                !uint.TryParse(marker[4], NumberStyles.None, CultureInfo.InvariantCulture, out var expectedInstructions))
            {
                throw new InvalidDataException($"Invalid generated section marker: {currentLine}");
            }

            var sectionName = marker[2];
            var chunkFunctions = new List<string>();
            StreamWriter? chunk = null;
            var instructionsInChunk = 0;
            var sectionInstructions = 0;
            var sectionFooterStarted = false;

            try
            {
                while ((currentLine = source.ReadLine()) is not null &&
                       !currentLine.StartsWith("// WSR_SECTION_END ", StringComparison.Ordinal))
                {
                    if (currentLine.StartsWith("    case 0x", StringComparison.Ordinal))
                    {
                        if (chunk is null || instructionsInChunk == instructionsPerTranslationUnit)
                        {
                            if (chunk is not null)
                            {
                                CloseTranslationUnit(chunk);
                                chunk = null;
                            }

                            var functionName = $"{sectionName}_part_{chunkFunctions.Count}";
                            chunkFunctions.Add(functionName);
                            chunk = OpenTranslationUnit(
                                Path.Combine(directory, $"recompiled_{functionName}.cpp"),
                                functionName);
                            instructionsInChunk = 0;
                        }

                        chunk.WriteLine(currentLine);
                        instructionsInChunk++;
                        sectionInstructions++;
                    }
                    else if (currentLine.StartsWith("    default:", StringComparison.Ordinal))
                    {
                        sectionFooterStarted = true;
                    }
                    else if (chunk is not null && !sectionFooterStarted && currentLine != "}")
                    {
                        chunk.WriteLine(currentLine);
                    }
                }
            }
            finally
            {
                if (chunk is not null)
                {
                    CloseTranslationUnit(chunk);
                }
            }

            if (currentLine is null || sectionInstructions != expectedInstructions)
            {
                throw new InvalidDataException(
                    $"Generated section {sectionName} contains {sectionInstructions} instructions; expected {expectedInstructions}.");
            }

            sections.Add(new CompiledSection(
                sectionName,
                address,
                expectedInstructions,
                chunkFunctions));
            currentLine = source.ReadLine();
            continue;
        }

        if (currentLine == "// WSR_IMAGE_BEGIN")
        {
            using var loader = CreateWriter(Path.Combine(directory, "recompiled_loader.cpp"));
            loader.WriteLine("#include \"recompiled.hpp\"");
            loader.WriteLine("namespace wsr_recomp {");
            while ((currentLine = source.ReadLine()) is not null &&
                   currentLine != "// WSR_IMAGE_END")
            {
                loader.WriteLine(currentLine);
            }

            if (currentLine is null)
            {
                throw new InvalidDataException("Generated source is missing its image-loader end marker.");
            }

            loader.WriteLine("} // namespace wsr_recomp");
            break;
        }

        currentLine = source.ReadLine();
    }

    if (sections.Count == 0)
    {
        throw new InvalidDataException("Generated source contains no executable PPC sections.");
    }

    WriteDispatcher(directory, sections, instructionsPerTranslationUnit);
    return sections;
}

static StreamWriter OpenTranslationUnit(string path, string functionName)
{
    var output = CreateWriter(path);
    output.WriteLine("#include \"recompiled.hpp\"");
    output.WriteLine("namespace wsr_recomp {");
    output.WriteLine($"void {functionName}(State& state) {{");
    output.WriteLine("    switch (state.pc) {");
    return output;
}

static void CloseTranslationUnit(StreamWriter output)
{
    output.WriteLine("        default: return;");
    output.WriteLine("    }");
    output.WriteLine("}");
    output.WriteLine("} // namespace wsr_recomp");
    output.Dispose();
}

static StreamWriter CreateWriter(string path) =>
    new(path, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

static string InlineSharedFunction(string line)
{
    if (line.Length == 0 ||
        char.IsWhiteSpace(line[0]) ||
        line.StartsWith("template ", StringComparison.Ordinal) ||
        !line.Contains('(') ||
        !line.EndsWith(" {", StringComparison.Ordinal))
    {
        return line;
    }

    return "inline " + line;
}

static void WriteDispatcher(
    string directory,
    IReadOnlyList<CompiledSection> sections,
    int instructionsPerTranslationUnit)
{
    using var output = CreateWriter(Path.Combine(directory, "recompiled_dispatch.cpp"));
    output.WriteLine("#include \"recompiled.hpp\"");
    output.WriteLine("#include <iomanip>");
    output.WriteLine("#include <sstream>");
    output.WriteLine("#include <stdexcept>");
    output.WriteLine("namespace wsr_recomp {");

    foreach (var section in sections)
    {
        foreach (var functionName in section.ChunkFunctions)
        {
            output.WriteLine($"void {functionName}(State& state);");
        }
    }

    output.WriteLine("void execute_one(State& state) {");
    output.WriteLine("    if ((state.pc & 3u) != 0u) throw std::runtime_error(\"Unaligned PowerPC program counter.\");");
    foreach (var section in sections)
    {
        var endAddress = (ulong)section.LoadAddress + (ulong)section.InstructionCount * sizeof(uint);
        output.WriteLine(
            $"    if (static_cast<std::uint64_t>(state.pc) >= 0x{section.LoadAddress:X8}ull && static_cast<std::uint64_t>(state.pc) < 0x{endAddress:X}ull) {{");
        output.WriteLine($"        const auto instruction = (state.pc - 0x{section.LoadAddress:X8}u) / 4u;");
        output.WriteLine($"        switch (instruction / {instructionsPerTranslationUnit}u) {{");
        for (var index = 0; index < section.ChunkFunctions.Count; index++)
        {
            output.WriteLine(
                $"        case {index}u: {section.ChunkFunctions[index]}(state); return;");
        }

        output.WriteLine("        default: break;");
        output.WriteLine("        }");
        output.WriteLine("    }");
    }

    output.WriteLine(
        "    throw std::runtime_error(\"PowerPC program counter is outside compiled text: \" + std::to_string(state.pc));");
    output.WriteLine("}");
    output.WriteLine("std::uint64_t run(State& state, std::uint64_t budget) {");
    output.WriteLine("    std::uint64_t executed = 0;");
    output.WriteLine("    while (executed < budget && !state.halted) {");
    output.WriteLine("        try { execute_one(state); }");
    output.WriteLine("        catch (const std::exception& exception) {");
    output.WriteLine("            std::ostringstream context;");
    output.WriteLine("            context << exception.what() << \" (PowerPC PC 0x\" << std::hex << std::uppercase");
    output.WriteLine("                    << std::setw(8) << std::setfill('0') << state.pc << \")\";");
    output.WriteLine("            throw std::runtime_error(context.str());");
    output.WriteLine("        }");
    output.WriteLine("        ++state.timebase;");
    output.WriteLine("        --state.decrementer;");
    output.WriteLine("        ++executed;");
    output.WriteLine("    }");
    output.WriteLine("    return executed;");
    output.WriteLine("}");
    output.WriteLine("} // namespace wsr_recomp");
}

static void RunCommand(string executable, string workingDirectory, params string[] arguments)
{
    var startInfo = new ProcessStartInfo
    {
        FileName = executable,
        WorkingDirectory = workingDirectory,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    foreach (var argument in arguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    using var process = Process.Start(startInfo)
        ?? throw new InvalidOperationException($"Could not start '{executable}'.");
    process.OutputDataReceived += (_, eventArgs) =>
    {
        if (eventArgs.Data is not null)
        {
            Console.Out.WriteLine(eventArgs.Data);
        }
    };
    process.ErrorDataReceived += (_, eventArgs) =>
    {
        if (eventArgs.Data is not null)
        {
            Console.Error.WriteLine(eventArgs.Data);
        }
    };
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException(
            $"'{executable}' failed with exit code {process.ExitCode}.");
    }
}

sealed record CompiledSection(
    string Name,
    uint LoadAddress,
    uint InstructionCount,
    IReadOnlyList<string> ChunkFunctions);
