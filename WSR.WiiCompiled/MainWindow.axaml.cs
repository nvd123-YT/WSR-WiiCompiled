using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace WSR.WiiCompiled;

public partial class MainWindow : Window
{
    private GraphicsApi _graphicsApi = GraphicsApi.Vulkan;
    private bool _changingRendererSelection;

    public MainWindow()
    {
        InitializeComponent();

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
            StatusText.Text = $"{api} selected. This preference is saved for the game renderer.";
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
    }
}
