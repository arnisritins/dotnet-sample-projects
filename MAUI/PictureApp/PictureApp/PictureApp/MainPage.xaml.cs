using PictureApp.Services;

namespace PictureApp;

public partial class MainPage : ContentPage
{
    private const string PicturesDirectory = "Pictures";

    public MainPage()
    {
        InitializeComponent();
    }

    private async void OnOpenFolder(object? sender, EventArgs e)
    {
        string dir = Path.Combine(FileSystem.AppDataDirectory, PicturesDirectory);

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{dir}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    private async void OnPictureSelect(object? sender, EventArgs e)
    {
        try
        {
            var file = await PickMedia();

            if (file == null)
            {
                return;
            }

            var processor = new PictureProcessor();

            var result = await processor.ProcessAsync(file, new PictureProcessorOptions
            {
                ShortestSide = 600,
                CompressionQuality = 90,
                Directory = PicturesDirectory,
            });

            await DisplayAlertAsync("Sccess", "Processed and saved.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    private static async Task<FileResult?> PickMedia()
    {
        var file = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions
        {
            Title = "Select Picture",
            SelectionLimit = 1,
        });

        if (file == null || file.Count == 0)
        {
            return null;
        }

        return file.First();
    }

    private static async Task<FileResult?> PickFile()
    {
        string[] strings = new[]
        {
            ".heic", ".heif", ".jpg", ".jpeg", ".png"
        };

        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, strings },
            }),
        });

        return file;
    }
}
