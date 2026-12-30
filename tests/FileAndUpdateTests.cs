using QRCodeMaker.Core;

namespace QRCodeMaker.Tests;

public class FileAndUpdateTests
{
    [Theory]
    [InlineData("", "QR code")]
    [InlineData("  ", "QR code")]
    [InlineData("example.com/a?b", "QR code example.com a b")]
    [InlineData("two\r\nlines", "QR code two lines")]
    [InlineData("dots...", "QR code dots")]
    public void File_names_are_ones_windows_accepts(string content, string name) => Assert.Equal(name, FileNames.For("QR code", content));

    [Fact]
    public void Long_names_are_cut_without_halving_an_emoji()
    {
        var name = FileNames.For("QR code", new string('a', 79) + "😀 more");
        Assert.Equal("QR code " + new string('a', 79), name);
    }

    [Theory]
    [InlineData("2.0.1", "2.0.0", true)]
    [InlineData("v2.1", "2.0.0", true)]
    [InlineData("2.0", "2.0.0.0", false)]
    [InlineData("1.0.0.4", "2.0.0", false)]
    [InlineData("soon", "2.0.0", false)]
    [InlineData(null, "2.0.0", false)]
    public void Only_a_higher_version_is_an_update(string? tag, string current, bool newer) => Assert.Equal(newer, Updates.Newer(tag, Version.Parse(current)) is not null);

    [Fact]
    public void Settings_come_back_after_a_restart()
    {
        var folder = Directory.CreateTempSubdirectory("QRCodeMaker-tests-").FullName;
        try
        {
            var path = Path.Combine(folder, "sub", "settings.json");
            var settings = Settings.Load(path);
            (settings.FileType, settings.Folder, settings.Dark, settings.Language, settings.Width) = (FileType.Svg, @"C:\Codes", true, "ja", 1000);
            settings.Save();
            var again = Settings.Load(path);
            Assert.Equal((FileType.Svg, @"C:\Codes", true, "ja", 1000d), (again.FileType, again.Folder, again.Dark, again.Language, again.Width));
            Assert.Contains("\"Svg\"", File.ReadAllText(path));
            File.WriteAllText(path, "{ broken");
            Assert.Equal(FileType.Png, Settings.Load(path).FileType);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
