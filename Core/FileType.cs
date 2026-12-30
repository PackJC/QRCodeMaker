namespace QRCodeMaker.Core;

public enum FileType { Png, Svg, Jpg }

public static class FileTypes
{
    public static string Extension(this FileType type) => type.ToString().ToLowerInvariant();

    /// <summary>The type a file name asks for, or null when it ends in something else.</summary>
    public static FileType? FromName(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".png" => FileType.Png,
        ".svg" => FileType.Svg,
        ".jpg" or ".jpeg" => FileType.Jpg,
        _ => null,
    };
}
