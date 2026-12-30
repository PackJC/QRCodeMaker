using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCodeMaker.Core;

namespace QRCodeMaker.Tests;

public sealed class MakerTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("QRCodeMaker-tests-").FullName;
    private readonly Maker maker;

    public MakerTests() => maker = new Maker(new Settings { Folder = folder }, new CultureInfo("en-US"));

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static string? Read(string path) => QrReader.Read(Pictures.Load(path, QrReader.LargestSide));

    [Fact]
    public void Starts_empty()
    {
        Assert.True(maker.IsEmpty);
        Assert.Null(maker.Preview);
        maker.Save();
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void The_code_follows_what_is_typed()
    {
        maker.Text = "one";
        var first = maker.Picture;
        Assert.True(maker.HasCode);
        maker.Text = "two";
        Assert.NotSame(first, maker.Picture);
        maker.Text = "";
        Assert.True(maker.IsEmpty);
    }

    [Fact]
    public void Saves_without_replacing_anything()
    {
        maker.Text = "https://example.com/a";
        maker.Save();
        maker.Text = "https://example.com?a";
        maker.Save();
        Assert.Equal(["QR code example.com a (2).png", "QR code example.com a.png"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("https://example.com/a", Read(Path.Combine(folder, "QR code example.com a.png")));
        Assert.Equal("https://example.com?a", Read(maker.SavedFile!));
        Assert.Equal(StatusKind.Good, maker.Status);
    }

    [Fact]
    public void Every_file_type_is_really_that_type()
    {
        maker.Text = "types";
        foreach (var (type, start) in new[] { (FileType.Png, "\u0089PNG"), (FileType.Svg, "<svg"), (FileType.Jpg, "\u00FF\u00D8\u00FF") })
        {
            maker.FileType = type;
            maker.Save();
            Assert.EndsWith("." + type.Extension(), maker.SavedFile);
            Assert.StartsWith(start, File.ReadAllText(maker.SavedFile!, System.Text.Encoding.Latin1));
        }
    }

    [Fact]
    public void Save_as_goes_by_the_name_that_was_typed()
    {
        maker.Text = "named";
        maker.SaveAs(Path.Combine(folder, "a.svg"));
        Assert.StartsWith("<svg", File.ReadAllText(Path.Combine(folder, "a.svg")));
        maker.SaveAs(Path.Combine(folder, "version 1.2"));
        Assert.Equal("named", Read(Path.Combine(folder, "version 1.2.png")));
        File.WriteAllText(Path.Combine(folder, "old.png"), "old");
        maker.SaveAs(Path.Combine(folder, "old.png"));
        Assert.Equal("named", Read(Path.Combine(folder, "old.png")));
        Assert.Equal(3, Directory.GetFiles(folder).Length);
    }

    [Fact]
    public void Trouble_with_saving_is_told_and_leaves_nothing_behind()
    {
        maker.Text = "x";
        maker.ChooseFolder(Path.Combine(folder, "gone"));
        maker.Save();
        Assert.Equal(StatusKind.Bad, maker.Status);
        Assert.Null(maker.SavedFile);

        var locked = Path.Combine(folder, "locked.png");
        File.WriteAllText(locked, "mine");
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read)) maker.SaveAs(locked);
        Assert.Equal(StatusKind.Bad, maker.Status);
        Assert.Equal("mine", File.ReadAllText(locked));
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public void Every_kind_makes_its_own_code()
    {
        (maker.WifiName, maker.WifiPassword, maker.FirstName, maker.EmailTo, maker.PhoneNumber) = ("Net", "pw", "Jane", "jane@example.com", "5550100");
        (maker.MessageNumber, maker.EventTitle, maker.StartDate, maker.Coordinates, maker.Text) = ("5550199", "Party", "12/31/2026", "1, 2", "plain");
        foreach (var (kind, start) in new[]
        {
            (ContentKind.Text, "plain"), (ContentKind.Wifi, "WIFI:"), (ContentKind.Contact, "BEGIN:VCARD"), (ContentKind.Email, "mailto:"), (ContentKind.Phone, "TEL:5550100"),
            (ContentKind.Message, "SMSTO:5550199"), (ContentKind.Event, "BEGIN:VEVENT"), (ContentKind.Location, "geo:1,2"),
        })
        {
            maker.Kind = kind;
            Assert.StartsWith(start, QrReader.Read(maker.Picture!.ToBitmap()));
        }
    }

    [Fact]
    public void Colors_and_logo_end_up_in_the_file()
    {
        var logo = Path.Combine(folder, "logo.png");
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(QrCodeTests.Logo(80, 80)) } };
        using (var file = File.Create(logo)) encoder.Save(file);
        maker.Text = "https://example.com";
        (maker.Ink, maker.Ground) = (Colors.Navy, Colors.Ivory);
        maker.SetLogo(logo);
        File.Delete(logo); // the picture must not stay locked
        Assert.Equal("logo.png", maker.LogoName);
        maker.Save();

        var saved = Pictures.Load(maker.SavedFile!, 5000);
        Assert.Equal(Colors.Ivory, Pixel(saved, 2, 2));
        Assert.Equal(Colors.Navy, Pixel(saved, 4 * 20 + 2, 4 * 20 + 2));
        Assert.Equal(220, Pixel(saved, saved.PixelWidth / 2, saved.PixelHeight / 2).R, 12.0);
        Assert.Equal("https://example.com", QrReader.Read(saved));

        static Color Pixel(BitmapSource picture, int x, int y)
        {
            var pixel = new byte[4];
            new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        }
    }

    [Fact]
    public void Warns_about_long_text_and_poor_colors()
    {
        maker.Text = new string('a', 2954);
        Assert.True(maker.IsEmpty);
        Assert.Equal(StatusKind.Bad, maker.Status);
        maker.Text = "short";
        Assert.Equal(StatusKind.Quiet, maker.Status);
        maker.Ink = Colors.Yellow;
        Assert.True(maker.HasCode);
        Assert.Equal(StatusKind.Bad, maker.Status);
    }

    [Fact]
    public void Clear_puts_everything_back()
    {
        (maker.Text, maker.Ink, maker.Ground, maker.Hidden, maker.Security) = ("x", Colors.Red, Colors.Beige, true, WifiSecurity.None);
        maker.Clear();
        Assert.Equal("", maker.Text);
        Assert.Equal((Colors.Black, Colors.White, false, WifiSecurity.Wpa), (maker.Ink, maker.Ground, maker.Hidden, maker.Security));
        Assert.True(maker.IsEmpty);
        Assert.Equal(folder, maker.Folder);
    }

    [Fact]
    public void Changing_the_language_keeps_what_was_filled_in()
    {
        maker.Text = "https://example.com/b";
        maker.Save();
        var (code, saved) = (maker.Picture, maker.SavedFile);
        maker.ShowAgain();
        Assert.Same(code, maker.Picture);
        Assert.Equal(saved, maker.SavedFile);
        Assert.Equal("https://example.com/b", maker.Text);
    }

    [Fact]
    public void A_file_that_is_no_picture_gives_a_clear_error()
    {
        var text = Path.Combine(folder, "notes.png");
        File.WriteAllText(text, "not a picture");
        Assert.Throws<InvalidDataException>(() => Pictures.Load(text, 100));
        File.WriteAllText(text, "");
        Assert.Throws<InvalidDataException>(() => Pictures.Load(text, 100));
        Assert.Throws<InvalidDataException>(() => maker.SetLogo(text));
        Assert.False(maker.HasLogo);
    }
}
