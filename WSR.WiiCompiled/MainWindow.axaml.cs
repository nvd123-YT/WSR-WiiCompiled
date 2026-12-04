using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace WSR.WiiCompiled;

public partial class MainWindow : Window
{
    private const string NativeBuildSemaphoreName = @"Local\WSR.WiiCompiled.NativeBuild";

    private GraphicsApi _graphicsApi = GraphicsApi.Vulkan;
    private bool _changingRendererSelection;
    private string? _selectedImagePath;
    private string? _keysPath;
    private Bitmap? _currentFrame;
    private readonly DispatcherTimer _memoryStatusTimer;
    private ulong _peakWorkingSetBytes;

    public MainWindow()
    {
        InitializeComponent();

        _memoryStatusTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _memoryStatusTimer.Tick += (_, _) => UpdateMemoryUsage();
        UpdateMemoryUsage();
        _memoryStatusTimer.Start();

        RendererSelection.ItemsSource = Enum.GetNames<GraphicsApi>();
        try
        {
            _graphicsApi = GraphicsApiPreference.Load();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            StatusText.Text = $"Could not load the saved graphics API preference; using Vulkan. {ex.Message}";
        }

        RendererSelection.SelectedItem = _graphicsApi.ToString();
        RendererSelection.SelectionChanged += OnRendererSelectionChanged;
        Closed += (_, _) =>
        {
            _memoryStatusTimer.Stop();
            _currentFrame?.Dispose();
        };
    }

    private void OnRendererSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_changingRendererSelection ||
            RendererSelection.SelectedItem is not string selected ||
            !Enum.TryParse<GraphicsApi>(selected, out var api))
        {
            return;
        }

        try
        {
            GraphicsApiPreference.Save(api);
            _graphicsApi = api;
            StatusText.Text = $"{api} selected and saved; the current native frame path does not use this setting yet.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = $"Could not save the graphics API preference: {ex.Message}";
            _changingRendererSelection = true;
            RendererSelection.SelectedItem = _graphicsApi.ToString();
            _changingRendererSelection = false;
        }
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose a Wii disc image",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Wii disc image")
                {
                    Patterns = ["*.wbfs", "*.iso"]
                }
            ]
        });

        if (files.Count == 1)
        {
            InspectImage(files[0].Path.LocalPath);
        }
    }

    private async void OnChooseKeysClick(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose local Wii key file",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("All files")
                {
                    Patterns = ["*"]
                }
            ]
        });

        if (files.Count == 1)
        {
            _keysPath = files[0].Path.LocalPath;
            StatusText.Text = $"Local keys selected: {Path.GetFileName(_keysPath)}.";
        }
    }

    private async void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedImagePath is null)
        {
            StatusText.Text = "Choose a valid Wii disc image before playing.";
            return;
        }

        using var buildSemaphore = new Semaphore(1, 1, NativeBuildSemaphoreName);
        if (!buildSemaphore.WaitOne(0))
        {
            StatusText.Text = "Another WSR native build is already running. Close the other launcher or wait for it to finish.";
            return;
        }

        PlayButton.IsEnabled = false;
        BuildProgressPanel.IsVisible = true;
        BuildProgressText.Text = "Preparing image and generated source...";
        BuildProgressBar.IsIndeterminate = true;
        BuildProgressBar.Value = 0;
        BuildPercentText.Text = "Native build progress: waiting for CMake";
        var elapsed = Stopwatch.StartNew();
        var buildInProgress = 1;
        string? terminalStatus = null;
        string? cleanupWarning = null;
        void ReportProgress(string message)
        {
            if (message.StartsWith("Temporary build cleanup still blocked", StringComparison.Ordinal))
            {
                cleanupWarning = message;
            }

            var elapsedText = elapsed.Elapsed.ToString(@"mm\:ss");
            var visibleMessage = message.Length > 180 ? message[..177] + "..." : message;
            var sourceFile = TryGetCppFileName(message);
            var buildPercentage = TryGetBuildPercentage(message);
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (Volatile.Read(ref buildInProgress) != 0)
                    {
                        if (buildPercentage is int percentage)
                        {
                            BuildProgressBar.IsIndeterminate = false;
                            BuildProgressBar.Value = percentage;
                            BuildPercentText.Text = $"Native build progress: {percentage}%";
                        }

                        if (sourceFile is not null)
                        {
                            BuildProgressText.Text =
                                $"Compiling {sourceFile}";
                        }
                        else if (message.StartsWith("Configuring native CMake", StringComparison.Ordinal))
                        {
                            BuildProgressText.Text = "Configuring native build...";
                        }
                        else if (message.StartsWith("Building native executable", StringComparison.Ordinal))
                        {
                            BuildProgressText.Text = "Starting native C++ build...";
                            BuildProgressBar.IsIndeterminate = true;
                            BuildProgressBar.Value = 0;
                            BuildPercentText.Text = "Native build progress: waiting for CMake";
                        }
                        else if (message.StartsWith("Built native executable", StringComparison.Ordinal))
                        {
                            BuildProgressBar.IsIndeterminate = false;
                            BuildProgressBar.Value = 100;
                            BuildPercentText.Text = "Native build progress: 100%";
                        }
                        else if (message.StartsWith("Starting native execution", StringComparison.Ordinal) ||
                                 message.StartsWith("Running native preview:", StringComparison.Ordinal))
                        {
                            BuildProgressText.Text = "Running native preview...";
                        }

                        StatusText.Text = $"Building native preview ({elapsedText})\n{visibleMessage}";
                    }
                });
        }

        ReportProgress("Starting image extraction and recompilation...");
        try
        {
            var frameData = await BuildAndRunAsync(
                _selectedImagePath,
                _keysPath,
                ReportProgress);
            if (frameData is null)
            {
                StatusText.Text = "No frame was produced. Wii GX/EFB rendering is not implemented yet.";
                return;
            }

            _currentFrame?.Dispose();
            using var frameStream = new MemoryStream(frameData);
            _currentFrame = new Bitmap(frameStream);
            GameFrame.Source = _currentFrame;
            ImagePanel.IsVisible = false;
            GameFrame.IsVisible = true;
            PreviewStatusPanel.IsVisible = true;
            BackButton.IsVisible = true;
            PreviewStatusText.Text = "Frame captured. Interactive gameplay requires the unfinished GX renderer and input devices.";
        }
        catch (Exception ex) when (
            ex is IOException or
            UnauthorizedAccessException or
            InvalidOperationException or
            NotSupportedException or
            ArgumentException or
            System.ComponentModel.Win32Exception)
        {
            terminalStatus = $"Native launch failed: {ex.Message}";
        }
        finally
        {
            Volatile.Write(ref buildInProgress, 0);
            BuildProgressPanel.IsVisible = false;
            PlayButton.IsEnabled = _selectedImagePath is not null;
            buildSemaphore.Release();
        }

        if (terminalStatus is not null)
        {
            StatusText.Text = cleanupWarning is null
                ? terminalStatus
                : $"{terminalStatus}\n{cleanupWarning}";
        }
    }

    private static string? TryGetCppFileName(string message)
    {
        var extensionIndex = message.IndexOf(".cpp", StringComparison.OrdinalIgnoreCase);
        if (extensionIndex < 0)
        {
            return null;
        }

        var fileNameStart = message.LastIndexOfAny(['\\', '/', ' ', '\t'], extensionIndex) + 1;
        return message.Substring(fileNameStart, extensionIndex - fileNameStart + 4);
    }

    private static int? TryGetBuildPercentage(string message)
    {
        var percentIndex = message.IndexOf('%');
        if (percentIndex >= 0 &&
            percentIndex + 1 < message.Length &&
            message[percentIndex + 1] == ']')
        {
            var numberStart = percentIndex - 1;
            while (numberStart >= 0 && char.IsDigit(message[numberStart]))
            {
                numberStart--;
            }

            var numberLength = percentIndex - numberStart - 1;
            var bracketIndex = numberStart;
            while (bracketIndex >= 0 && char.IsWhiteSpace(message[bracketIndex]))
            {
                bracketIndex--;
            }

            if (numberLength > 0 &&
                bracketIndex >= 0 &&
                message[bracketIndex] == '[' &&
                int.TryParse(message.Substring(numberStart + 1, numberLength), out var percentage) &&
                percentage is >= 0 and <= 100)
            {
                return percentage;
            }
        }

        var bracketStart = message.IndexOf('[');
        var bracketEnd = bracketStart >= 0
            ? message.IndexOf(']', bracketStart + 1)
            : -1;
        if (bracketEnd <= bracketStart)
        {
            return null;
        }

        var step = message.Substring(bracketStart + 1, bracketEnd - bracketStart - 1).Split('/');
        if (step.Length != 2 ||
            !int.TryParse(step[0], out var currentStep) ||
            !int.TryParse(step[1], out var totalSteps) ||
            currentStep < 1 ||
            totalSteps < currentStep)
        {
            return null;
        }

        return (int)Math.Round(currentStep * 100d / totalSteps);
    }

    private void OnBackClick(object? sender, RoutedEventArgs e)
    {
        GameFrame.IsVisible = false;
        PreviewStatusPanel.IsVisible = false;
        BackButton.IsVisible = false;
        ImagePanel.IsVisible = true;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        if (files is null || files.Length == 0)
        {
            StatusText.Text = "No file was provided.";
            return;
        }

        if (files.Length != 1)
        {
            StatusText.Text = "Drop one .wbfs or .iso file at a time.";
            return;
        }

        InspectImage(files[0].Path.LocalPath);
    }

    private void InspectImage(string path)
    {
        var result = DiscImageInspector.Inspect(path);
        StatusText.Text = result.Message;
        _selectedImagePath = result.IsValid ? path : null;
        PlayButton.IsEnabled = result.IsValid;
    }

    private void UpdateMemoryUsage()
    {
        try
        {
            var usage = ProcessTreeMemoryUsage.GetCurrentProcessTreeUsage();
            _peakWorkingSetBytes = Math.Max(_peakWorkingSetBytes, usage.WorkingSetBytes);
            MemoryUsageText.Text =
                $"WSR process RAM: {usage.WorkingSetBytes / (1024d * 1024 * 1024):F2} GiB working set " +
                $"(peak {_peakWorkingSetBytes / (1024d * 1024 * 1024):F2} GiB; " +
                $"{usage.PrivateBytes / (1024d * 1024 * 1024):F2} GiB private)";
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or Win32Exception)
        {
            MemoryUsageText.Text = $"WSR process RAM unavailable: {ex.Message}";
        }
    }

    private static async Task<byte[]?> BuildAndRunAsync(
        string imagePath,
        string? keysPath,
        Action<string> reportProgress)
    {
        var outputDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WSR-WiiCompiled",
            "native-game",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);

        try
        {
            var sourcePath = Path.Combine(outputDirectory, "recompiled.cpp");
            var framePath = Path.Combine(outputDirectory, "frame.bmp");
            var cliAssembly = Path.Combine(
                AppContext.BaseDirectory,
                "WSR.WiiCompiled.Recompiler.Cli.dll");
            if (!File.Exists(cliAssembly))
            {
                throw new FileNotFoundException(
                    "The recompiler CLI was not included with this application build.",
                    cliAssembly);
            }

            var cliArguments = new List<string>
            {
                cliAssembly,
                imagePath,
                sourcePath
            };
            if (keysPath is not null)
            {
                cliArguments.Add("--keys");
                cliArguments.Add(keysPath);
            }

            cliArguments.Add("--native");
            await RunProcessAsync(
                "dotnet",
                outputDirectory,
                cliArguments,
                reportProgress);

            var executable = OperatingSystem.IsWindows()
                ? Path.Combine(outputDirectory, "native-build", "Release", "wsr_recompiled.exe")
                : Path.Combine(outputDirectory, "native-build", "wsr_recompiled");
            if (!File.Exists(executable))
            {
                throw new FileNotFoundException("The native executable was not produced.", executable);
            }

            reportProgress("Starting native execution (up to 10,000,000 instructions)...");
            await RunProcessAsync(
                executable,
                outputDirectory,
                ["10000000", framePath],
                reportProgress);
            return File.Exists(framePath)
                ? await File.ReadAllBytesAsync(framePath)
                : null;
        }
        finally
        {
            await DeleteTemporaryBuildDirectoryAsync(outputDirectory, reportProgress);
        }
    }

    private static async Task DeleteTemporaryBuildDirectoryAsync(
        string directory,
        Action<string> reportProgress)
    {
        const int maximumAttempts = 30;
        Exception? lastError = null;
        reportProgress("Waiting for native compiler files to unlock before cleanup.");
        for (var attempt = 0; attempt < maximumAttempts; attempt++)
        {
            try
            {
                Directory.Delete(directory, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lastError = ex;
                if (attempt + 1 < maximumAttempts)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500));
                }
            }
        }

        reportProgress(
            $"Temporary build cleanup still blocked after {maximumAttempts} attempts. Files remain at {directory}. {lastError?.Message}");
    }

    private static async Task RunProcessAsync(
        string executable,
        string workingDirectory,
        IEnumerable<string> arguments,
        Action<string> reportProgress)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start '{executable}'.");
        var standardOutput = new StringBuilder();
        var standardError = new StringBuilder();
        var outputTask = ReadProcessOutputAsync(process.StandardOutput, standardOutput, reportProgress);
        var errorTask = ReadProcessOutputAsync(process.StandardError, standardError, reportProgress);
        await process.WaitForExitAsync();
        await Task.WhenAll(outputTask, errorTask);

        if (process.ExitCode != 0)
        {
            var error = standardError.ToString();
            var output = standardOutput.ToString();
            var details = string.IsNullOrWhiteSpace(error) ? output : error;
            throw new InvalidOperationException(
                $"'{Path.GetFileName(executable)}' exited with code {process.ExitCode}. {details.Trim()}");
        }
    }

    private static async Task ReadProcessOutputAsync(
        StreamReader reader,
        StringBuilder capturedOutput,
        Action<string> reportProgress)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            capturedOutput.AppendLine(line);
            if (!string.IsNullOrWhiteSpace(line))
            {
                reportProgress(line);
            }
        }
    }
}
