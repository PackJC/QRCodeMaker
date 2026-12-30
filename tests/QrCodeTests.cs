using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCodeMaker.Core;

namespace QRCodeMaker.Tests;

public class QrCodeTests
{
    internal static BitmapSource Open(byte[] file)
    {
        var picture = BitmapFrame.Create(new MemoryStream(file), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        picture.Freeze();
        return picture;
    }

    internal static BitmapSource Logo(int width, int height)
    {
        var bytes = Enumerable.Range(0, width * height).SelectMany(i => new byte[] { 40, (byte)(i % 200), 220, 255 }).ToArray();
        var logo = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bytes, width * 4);
        logo.Freeze();
        return logo;
    }

    private static string? RoundTrip(string text, FileType type, BitmapSource? logo = null, Color? ink = null, Color? ground = null)
    {
        var code = QrCode.TryMake(text, logo is not null);
        Assert.NotNull(code);
        return QrReader.Read(Open(new QrPicture(code, ink ?? Colors.Black, ground ?? Colors.White, logo).ToFile(type)));
    }

    public static TheoryData<string> Texts => new()
    {
        "https://example.com/path?a=1&b=two#three", "é", "Café Zoë, ¿qué tal?", "日本語のテキスト", "Привет, мир", "مرحبا بالعالم", "😀 party 🎉", "12345678901234567890",
        "BEGIN:VCARD\r\nVERSION:3.0\r\nN:Müller;Zoë;;;\r\nFN:Zoë Müller\r\nEND:VCARD", new string('x', 1000), string.Concat(Enumerable.Repeat("дом ", 200)),
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void Saved_codes_say_what_was_typed(string text)
    {
        Assert.Equal(text, RoundTrip(text, FileType.Png));
        Assert.Equal(text, RoundTrip(text, FileType.Jpg));
        Assert.Equal(text, RoundTrip(text, FileType.Png, Logo(300, 300)));
        Assert.Equal(text, RoundTrip(text, FileType.Png, Logo(400, 100), Colors.DarkGreen, Colors.LightYellow));
    }

    [Fact]
    public void Codes_of_every_length_can_be_read_with_a_logo()
    {
        for (var length = 1; length <= 400; length += 19)
        {
            var text = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i * 7 % 26)));
            Assert.Equal(text, RoundTrip(text, FileType.Png, Logo(200, 200)));
        }
    }

    [Fact]
    public void The_longest_text_that_fits_can_be_read()
    {
        var text = string.Concat(Enumerable.Range(0, 2953).Select(i => (char)('a' + i * 7 % 26)));
        Assert.Equal(text, RoundTrip(text, FileType.Png));
        Assert.Null(QrCode.TryMake(text + "a", withLogo: false));
        Assert.Equal(text[..2331], RoundTrip(text[..2331], FileType.Png, Logo(200, 200)));
        Assert.Null(QrCode.TryMake(text[..2332], withLogo: true));
    }

    [Fact]
    public void Pictures_have_sharp_even_squares()
    {
        var code = QrCode.TryMake("sharp", false)!;
        var picture = Open(new QrPicture(code, Colors.Black, Colors.White).ToFile(FileType.Png));
        Assert.Equal(code.Size * 20, picture.PixelWidth);
        Assert.Equal(code.Size * 20, picture.PixelHeight);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, picture.PixelWidth * 4, 0);
        for (var y = 0; y < picture.PixelHeight; y++)
        {
            for (var x = 0; x < picture.PixelWidth; x++)
            {
                Assert.Equal(code.IsDark(x / 20, y / 20) ? 0 : 255, pixels[(y * picture.PixelWidth + x) * 4]);
            }
        }
    }

    [Fact]
    public void A_logo_leaves_the_rest_of_the_picture_as_sharp()
    {
        var code = QrCode.TryMake("sharp", true)!;
        var picture = new QrPicture(code, Colors.Navy, Colors.Ivory, Logo(90, 90)).ToBitmap();
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, picture.PixelWidth * 4, 0);
        for (var y = 0; y < picture.PixelHeight / 3; y++) // above the logo
        {
            for (var x = 0; x < picture.PixelWidth; x++)
            {
                var at = (y * picture.PixelWidth + x) * 4;
                Assert.Equal(code.IsDark(x / 20, y / 20) ? Colors.Navy : Colors.Ivory, Color.FromRgb(pixels[at + 2], pixels[at + 1], pixels[at]));
            }
        }
    }

    [Fact]
    public void Svg_holds_the_same_squares()
    {
        var code = QrCode.TryMake("sharp", false)!;
        var svg = Encoding.UTF8.GetString(new QrPicture(code, Colors.Navy, Colors.White).ToFile(FileType.Svg));
        Assert.StartsWith("<svg ", svg);
        Assert.Contains("#000080", svg);
        Assert.DoesNotContain("<image", svg);
        var dark = 0;
        foreach (System.Text.RegularExpressions.Match bar in System.Text.RegularExpressions.Regex.Matches(svg, @"M(\d+) (\d+)h(\d+)v1h-\3z"))
        {
            for (var i = 0; i < int.Parse(bar.Groups[3].Value); i++, dark++) Assert.True(code.IsDark(int.Parse(bar.Groups[1].Value) + i, int.Parse(bar.Groups[2].Value)));
        }
        Assert.Equal(Enumerable.Range(0, code.Size * code.Size).Count(i => code.IsDark(i % code.Size, i / code.Size)), dark);
    }

    [Fact]
    public void Svg_holds_the_logo() =>
        Assert.Contains("data:image/png;base64,", Encoding.UTF8.GetString(new QrPicture(QrCode.TryMake("x", true)!, Colors.Black, Colors.White, Logo(50, 20)).ToFile(FileType.Svg)));

    [Fact]
    public void Colors_that_phones_cannot_read_are_noticed()
    {
        Assert.True(QrPicture.IsEasyToScan(Colors.Black, Colors.White));
        Assert.True(QrPicture.IsEasyToScan(Colors.DarkRed, Colors.LightYellow));
        Assert.False(QrPicture.IsEasyToScan(Colors.White, Colors.Black));
        Assert.False(QrPicture.IsEasyToScan(Colors.Yellow, Colors.White));
        Assert.False(QrPicture.IsEasyToScan(Colors.Black, Colors.Black));
    }

    [Fact]
    public void Reads_a_small_turned_code_in_a_large_picture()
    {
        var code = new QrPicture(QrCode.TryMake("https://example.com/poster", false)!, Colors.Black, Colors.White);
        var scene = new DrawingVisual();
        using (var context = scene.RenderOpen())
        {
            context.DrawRectangle(new LinearGradientBrush(Colors.SandyBrown, Colors.SteelBlue, 30), null, new Rect(0, 0, 3600, 2400));
            context.PushTransform(new TranslateTransform(2300, 900));
            context.PushTransform(new RotateTransform(23));
            context.DrawImage(new DrawingImage(code.Drawing), new Rect(0, 0, 420, 420));
        }
        var picture = new RenderTargetBitmap(3600, 2400, 96, 96, PixelFormats.Pbgra32);
        picture.Render(scene);
        picture.Freeze();
        Assert.Equal("https://example.com/poster", QrReader.Read(picture));
    }

    [Fact]
    public void Reads_light_on_dark_and_see_through_pictures()
    {
        Assert.Equal("inverted", RoundTrip("inverted", FileType.Png, null, Colors.White, Colors.Black));
        var code = QrCode.TryMake("see-through", false)!;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            for (var i = 0; i < code.Size * code.Size; i++) if (code.IsDark(i % code.Size, i / code.Size)) context.DrawRectangle(Brushes.Black, null, new Rect(i % code.Size * 8, i / code.Size * 8, 8, 8));
        }
        var picture = new RenderTargetBitmap(code.Size * 8, code.Size * 8, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        Assert.Equal("see-through", QrReader.Read(picture));
    }

    [Fact]
    public void A_picture_without_a_code_gives_nothing() => Assert.Null(QrReader.Read(Logo(500, 300)));
}
