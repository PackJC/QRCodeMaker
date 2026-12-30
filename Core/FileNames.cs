using System.Text;

namespace QRCodeMaker.Core;

public static class FileNames
{
    private const int MaxLength = 80;
    private static readonly HashSet<char> Invalid = [.. Path.GetInvalidFileNameChars()];

    /// <summary>Turns what a code holds into a name Windows accepts, after a fixed start.</summary>
    public static string For(string start, string content)
    {
        var name = new StringBuilder();
        foreach (var c in content) name.Append(Invalid.Contains(c) || char.IsControl(c) ? ' ' : c);

        var clean = string.Join(' ', name.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > MaxLength)
        {
            // Don't cut an emoji in half
            var end = char.IsHighSurrogate(clean[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            clean = clean[..end];
        }
        clean = clean.Trim(' ', '.');
        return clean.Length == 0 ? start : $"{start} {clean}";
    }

    /// <summary>Saves into the folder without ever replacing a file that is already there.</summary>
    public static string SaveNew(string folder, string name, string extension, byte[] contents)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
        for (var n = 1; ; n++)
        {
            var target = Path.Combine(folder, n == 1 ? $"{name}.{extension}" : $"{name} ({n}).{extension}");
            if (Path.Exists(target)) continue;
            try
            {
                WriteWhole(target, contents, replace: false);
                return target;
            }
            catch (IOException) when (Path.Exists(target))
            {
                // Something else took the name in the meantime: try the next one
            }
        }
    }

    /// <summary>Writes beside the target first, so a full disk never leaves half a file or ruins the old one.</summary>
    public static void WriteWhole(string target, byte[] contents, bool replace)
    {
        var unfinished = Path.Combine(Path.GetDirectoryName(target)!, $"~{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(unfinished, contents);
            File.Move(unfinished, target, replace);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }
}
