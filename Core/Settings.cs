using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace QRCodeMaker.Core;

/// <summary>What the app remembers between visits, kept in a small text file. What you put in a code is never kept.</summary>
public sealed class Settings
{
    public FileType FileType { get; set; } = FileType.Png;
    public string Folder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
    public bool Dark { get; set; } = WindowsUsesDark();
    /// <summary>Null follows Windows.</summary>
    public string? Language { get; set; }
    public double Width { get; set; } = 960;
    public double Height { get; set; } = 660;

    [JsonIgnore]
    public string? Path { get; private init; }

    public static string AppFolder =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QRCodeMaker");

    public static Settings Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize(File.ReadAllText(path), JsonFormat.Default.Settings) is { } saved)
            {
                return new Settings
                {
                    Path = path,
                    FileType = Enum.IsDefined(saved.FileType) ? saved.FileType : FileType.Png,
                    Folder = string.IsNullOrWhiteSpace(saved.Folder) ? new Settings().Folder : saved.Folder,
                    Dark = saved.Dark,
                    Language = saved.Language,
                    Width = double.IsFinite(saved.Width) ? saved.Width : 960,
                    Height = double.IsFinite(saved.Height) ? saved.Height : 660,
                };
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A damaged settings file is no reason not to start
        }
        return new Settings { Path = path };
    }

    public void Save()
    {
        if (Path is null) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, JsonSerializer.Serialize(this, JsonFormat.Default.Settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The app works without them too, and asks nothing of the user
        }
    }

    private static bool WindowsUsesDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
}
