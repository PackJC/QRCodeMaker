using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace QRCodeMaker.Core;

public sealed record Language(string Code, string Name);

/// <summary>A text that is looked up each time it is shown, so it follows when the language is changed.</summary>
public sealed record Phrase(string Key, params object?[] Values)
{
    public override string ToString() => Texts.Of(Key, Values);
}

/// <summary>
/// Everything the app says, in the chosen language. Each language is one file in the Languages folder:
/// adding a file there adds the language to the app and to the installer.
/// </summary>
public sealed class Texts : INotifyPropertyChanged
{
    private const string Fallback = "en";
    private const string Folder = "Languages/";
    private static readonly Assembly App = Assembly.GetExecutingAssembly();
    private static readonly HashSet<string> Codes =
        [.. App.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Select(n => Path.GetFileNameWithoutExtension(n[Folder.Length..]))];
    private static readonly Dictionary<string, string> English = Read(Fallback);

    // Only read when the list is opened, so that the app doesn't open every language each time it starts
    private static readonly Lazy<IReadOnlyList<Language>> AllLanguages = new(() =>
        [.. Codes.Select(c => new Language(c, Read(c)["LanguageName"])).OrderBy(l => l.Code != Fallback).ThenBy(l => l.Name, StringComparer.InvariantCulture)]);

    private Dictionary<string, string> words = English;

    public event PropertyChangedEventHandler? PropertyChanged;

    public static Texts Now { get; } = new();
    public static IReadOnlyList<Language> Languages => AllLanguages.Value;

    public string Code { get; private set; } = Fallback;
    public bool RightToLeft => CultureInfo.GetCultureInfo(Code).TextInfo.IsRightToLeft;

    public string this[string key] => words.GetValueOrDefault(key) ?? English.GetValueOrDefault(key) ?? key;

    /// <summary>A text with its {0} filled in.</summary>
    public static string Of(string key, params object?[] values) =>
        values.Length == 0 ? Now[key] : string.Format(CultureInfo.InvariantCulture, Now[key], [.. values.Select(v => v is string text ? Now.Keep(text) : v)]);

    /// <summary>Whether a text is written from right to left, going by its first letter. Null when it has no letters.</summary>
    public static bool? RunsRightToLeft(string text)
    {
        var letter = text.FirstOrDefault(char.IsLetter);
        return letter == default ? null : letter is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF';
    }

    /// <summary>
    /// Keeps a name readable when it runs the other way than the rest of the window. Without this,
    /// an English name that ends in a question mark would start with it in Arabic.
    /// </summary>
    public string Keep(string text)
    {
        const char leftToRight = '\u200E', rightToLeft = '\u200F'; // invisible marks
        if (RunsRightToLeft(text) is not { } runsRightToLeft || runsRightToLeft == RightToLeft) return text;
        var mark = runsRightToLeft ? rightToLeft : leftToRight;
        return mark + text + mark;
    }

    /// <summary>Switches to this language, or to the one Windows uses when it is null or unknown.</summary>
    public void Use(string? code)
    {
        Code = new[] { code, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName }.FirstOrDefault(c => c is not null && Codes.Contains(c)) ?? Fallback;
        words = Code == Fallback ? English : Read(Code);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private static Dictionary<string, string> Read(string code)
    {
        using var file = App.GetManifestResourceStream($"{Folder}{code}.json")!;
        return JsonSerializer.Deserialize(file, JsonFormat.Default.DictionaryStringString)!;
    }
}
