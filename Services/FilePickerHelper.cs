using System.Diagnostics;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace CloudmoreEMH.Services;

public static class FilePickerHelper
{
    public static async Task<IReadOnlyList<string>> PickImagesAsync()
    {
        try
        {
            var window = App.MainWindow;
            if (window is null) return [];
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.PicturesLibrary,
                ViewMode = PickerViewMode.Thumbnail
            };
            foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" })
                picker.FileTypeFilter.Add(extension);
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
            var files = await picker.PickMultipleFilesAsync();
            return files?.Select(x => x.Path).Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? [];
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("pick-images", ex);
            return [];
        }
    }

    public static async Task<string?> PickSaveDocxAsync(string suggestedName)
    {
        try
        {
            var window = App.MainWindow;
            if (window is null) return null;
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = AppPaths.SafeFileName(suggestedName)
            };
            picker.FileTypeChoices.Add("Word 文档", [".docx"]);
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
            var file = await picker.PickSaveFileAsync();
            return file?.Path;
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("save-docx", ex);
            return null;
        }
    }

    public static string CopyImageToLibrary(string sourcePath)
    {
        var extension = Path.GetExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(extension)) extension = ".png";
        var name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var target = Path.Combine(AppPaths.ImagesFolder, name);
        File.Copy(sourcePath, target, false);
        return target;
    }

    public static void OpenPath(string path)
    {
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("open-path", ex);
        }
    }

    public static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("open-folder", ex);
        }
    }
}
