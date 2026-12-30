using System.Text.Json;
using System.Text.RegularExpressions;
using QRCodeMaker.Core;

namespace QRCodeMaker.Tests;

// These use their own Texts, because Texts.Now is shared with the tests that run at the same time
public class LanguageTests
{
    public static TheoryData<string> Codes => new(Texts.Languages.Select(l => l.Code));

    private static Dictionary<string, string> Read(string code)
    {
        using var file = typeof(Texts).Assembly.GetManifestResourceStream($"Languages/{code}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }

    private static string Blanks(string text) => string.Concat(Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_language_is_complete(string code)
    {
        var english = Read("en");
        var words = Read(code);
        Assert.Equal(english.Keys.Order(), words.Keys.Order());
        Assert.All(words, w =>
        {
            Assert.False(string.IsNullOrWhiteSpace(w.Value), w.Key + " is empty");
            Assert.Equal(Blanks(english[w.Key]), Blanks(w.Value));
        });
        Assert.DoesNotContain(words["FileName"], Path.GetInvalidFileNameChars().Select(c => c.ToString()));
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_language_can_be_chosen(string code)
    {
        var texts = new Texts();
        texts.Use(code);
        Assert.Equal((code, Read(code)["Ready"], code == "ar"), (texts.Code, texts["Ready"], texts.RightToLeft));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("xx")]
    public void An_unknown_language_follows_Windows(string? code)
    {
        var texts = new Texts();
        texts.Use(code);
        Assert.Contains(texts.Code, Texts.Languages.Select(l => l.Code));
    }

    [Fact]
    public void Names_keep_their_own_direction()
    {
        var texts = new Texts();
        texts.Use("en");
        Assert.Equal("Why?", texts.Keep("Why?"));
        Assert.Equal("\u200Fلماذا؟\u200F", texts.Keep("لماذا؟"));
        texts.Use("ar");
        Assert.Equal("\u200EWhy?\u200E", texts.Keep("Why?"));
        Assert.Equal("لماذا؟", texts.Keep("لماذا؟"));
        Assert.Equal("2.0.0", texts.Keep("2.0.0"));
    }

    [Fact]
    public void The_app_and_its_texts_match()
    {
        var english = Read("en");
        string[] files = [.. Directory.GetFiles(Source("Windows")), .. Directory.GetFiles(Source("Core")), Source("App.xaml.cs"), Source("Themes", "Styles.xaml"), Source("installer", "build.ps1")];
        var code = string.Concat(files.Select(File.ReadAllText));
        var asked = Regex.Matches(code, "local:Text (\\w+)|(?:Texts\\.Of|Need|Named)\\(\"(\\w+)\"|Texts\\.Now\\[\"(\\w+)\"\\]").Select(m => m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).Distinct().ToList();
        Assert.True(asked.Count > 100);
        Assert.Empty(asked.Except(english.Keys));
        Assert.DoesNotContain(english.Keys, key => !Regex.IsMatch(code, $"\\b{key}\\b")); // texts nothing uses any more
    }

    internal static string Source(params string[] parts)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "QRCodeMaker.sln"))) folder = folder.Parent;
        return Path.Combine([folder!.FullName, .. parts]);
    }
}
