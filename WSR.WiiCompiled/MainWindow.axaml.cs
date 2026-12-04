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
    private GraphicsApi _graphicsApi = GraphicsApi.Vulkan;
    private bool _changingRendererSelection;
    private string? _selectedImagePath;
    private string? _keysPath;
    private Bitmap? _currentFrame;
    private ProcessTreeMemoryLimit? _memoryLimit;
    private readonly DispatcherTimer _memoryStatusTimer;

    public MainWindow()
    {
        InitializeComponent();

        _memoryStatusTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _memoryStatusTimer.Tick += (_, _) => UpdateMemoryUsage();
        try
        {
            _memoryLimit = ProcessTreeMemoryLimit.AttachToCurrentProcess();
            UpdateMemoryUsage();
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or Win32Exception)
        {
            MemoryUsageText.Text = $"8 GB build memory cap unavailable: {ex.Message}";
        }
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
            _memoryLimit?.Dispose();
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
        if (_memoryLimit is null)
        {
            StatusText.Text = "Native preview is disabled because its 8 GB memory limit could not be enforced.";
            return;
        }

        if (_selectedImagePath is null)
        {
            StatusText.Text = "Choose a valid Wii disc image before playing.";
            return;
        }

        PlayButton.IsEnabled = false;
        var elapsed = Stopwatch.StartNew();
        void ReportProgress(string message)
        {
            var elapsedText = elapsed.Elapsed.ToString(@"mm\:ss");
            var visibleMessage = message.Length > 180 ? message[..177] + "..." : message;
            Dispatcher.UIThread.Post(
                () => StatusText.Text = $"Building native preview ({elapsedText})\n{visibleMessage}");
        }

        ReportProgress("Starting image extraction and recompilation...");
        try
        {
            var frameData = await BuildAndRunAsync(_selectedImagePath, _keysPath, ReportProgress);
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
            StatusText.Text = $"Native launch failed: {ex.Message}";
        }
        finally
        {
            PlayButton.IsEnabled = _selectedImagePath is not null && _memoryLimit is not null;
        }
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
        PlayButton.IsEnabled = result.IsValid && _memoryLimit is not null;
    }

    private void UpdateMemoryUsage()
    {
        if (_memoryLimit is null)
        {
            return;
        }

        try
        {
            var memoryGiB = _memoryLimit.GetPrivateMemoryUsage() / (1024d * 1024 * 1024);
            MemoryUsageText.Text = $"Build memory (all WSR previews): {memoryGiB:F2} / 8.00 GB cap";
        }
        catch (Win32Exception ex)
        {
            MemoryUsageText.Text = $"Build memory status unavailable: {ex.Message}";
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
            await RunProcessAsync("dotnet", outputDirectory, cliArguments, reportProgress);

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
            try
            {
                Directory.Delete(outputDirectory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                reportProgress($"Temporary build cleanup failed: {ex.Message}");
            }
        }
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
        await Task.WhenAll(process.WaitForExitAsync(), outputTask, errorTask);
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
