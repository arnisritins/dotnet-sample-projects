using PictureApp.Services;

namespace PictureApp;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
    }

    private async void OnPictureSelect(object? sender, EventArgs e)
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select a picture",
                FileTypes = FilePickerFileType.Images,
            });

            if (file == null)
            {
                return;
            }

            var processor = new PictureProcessor();

            var result = await processor.ProcessAsync(file, new PictureProcessorOptions
            {
                ShortestSide = 600,
                CompressionQuality = 90,
                Directory = "Pictures",
            });

            await DisplayAlertAsync("Sccess", "Processed and saved.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }
}
