using System.Text;
using System.Security.Cryptography;
using System.Diagnostics;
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
        BuildNativeProject(outputDirectory, Path.GetFileName(outputPath));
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

static void BuildNativeProject(string directory, string generatedSourceName)
{
    var runner = $$"""
        #include "{{generatedSourceName}}"

        #include <cstdint>
        #include <fstream>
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
              std::cout << "Executed " << executed << " instructions; VI output is not enabled yet.\n";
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
        add_executable(wsr_recompiled runner.cpp wsr_wii_runtime.cpp)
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
    RunCommand("cmake", directory, "--build", buildDirectory, "--config", "Release");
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
