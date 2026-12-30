using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QRCodeMaker.Core;

/// <summary>A code with its colors and logo, ready to show or save. Everything is measured in squares of the code.</summary>
public sealed class QrPicture
{
    private const int PixelsPerSquare = 20;
    private const double LogoShare = 0.2;

    private readonly QrCode code;
    private readonly Color ink;
    private readonly Color ground;
    private readonly BitmapSource? logo;
    private readonly Rect logoPlace = Rect.Empty;
    private readonly Int32Rect cleared;
    private readonly List<Int32Rect> bars = [];

    public QrPicture(QrCode code, Color ink, Color ground, BitmapSource? logo = null)
    {
        (this.code, this.ink, this.ground, this.logo) = (code, ink, ground, logo);
        if (logo is not null) (logoPlace, cleared) = PlaceLogo(code.Size, (double)logo.PixelWidth / logo.PixelHeight);

        for (var y = 0; y < code.Size; y++)
        {
            for (var x = 0; x < code.Size; x++)
            {
                var start = x;
                while (x < code.Size && Shows(x, y)) x++;
                if (x > start) bars.Add(new Int32Rect(start, y, x - start, 1));
            }
        }
        Drawing = Draw();
    }

    public Drawing Drawing { get; }

    /// <summary>Phones look for dark squares on a light ground, and need a clear difference between the two.</summary>
    public static bool IsEasyToScan(Color ink, Color ground) => (Brightness(ground) + 0.05) / (Brightness(ink) + 0.05) >= 3;

    public byte[] ToFile(FileType type) => type switch
    {
        FileType.Svg => new UTF8Encoding(false).GetBytes(ToSvg()),
        FileType.Jpg => Encode(ToBitmap(), new JpegBitmapEncoder { QualityLevel = 95 }),
        _ => logo is null ? code.ToPng(PixelsPerSquare, ink, ground) : Encode(ToBitmap(), new PngBitmapEncoder()),
    };

    public BitmapSource ToBitmap() => logo is null ? Squares() : AddLogo(Squares(), logo);

    // Two colors need one bit per pixel. That is much faster than drawing the squares
    private BitmapSource Squares()
    {
        var side = code.Size * PixelsPerSquare;
        var stride = (side + 7) / 8;
        var pixels = new byte[stride * side];
        foreach (var bar in bars)
        {
            var line = pixels.AsSpan(bar.Y * PixelsPerSquare * stride, stride);
            for (var x = bar.X * PixelsPerSquare; x < (bar.X + bar.Width) * PixelsPerSquare; x++) line[x >> 3] |= (byte)(0x80 >> (x & 7));
        }
        for (var y = 0; y < side; y += PixelsPerSquare)
        {
            var line = pixels.AsSpan(y * stride, stride);
            for (var copy = 1; copy < PixelsPerSquare; copy++) line.CopyTo(pixels.AsSpan((y + copy) * stride, stride));
        }
        var picture = BitmapSource.Create(side, side, 96, 96, PixelFormats.Indexed1, new BitmapPalette([ground, ink]), pixels, stride);
        picture.Freeze();
        return picture;
    }

    private BitmapSource AddLogo(BitmapSource squares, BitmapSource logo)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(squares, new Rect(0, 0, squares.PixelWidth, squares.PixelHeight));
            context.PushTransform(new ScaleTransform(PixelsPerSquare, PixelsPerSquare));
            context.DrawImage(logo, logoPlace);
        }
        var picture = new RenderTargetBitmap(squares.PixelWidth, squares.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        // Without see-through pixels, which some programs show as black
        var solid = new FormatConvertedBitmap(picture, PixelFormats.Bgr24, null, 0);
        solid.Freeze();
        return solid;
    }

    private string ToSvg()
    {
        var size = code.Size;
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{size * PixelsPerSquare}\" height=\"{size * PixelsPerSquare}\" viewBox=\"0 0 {size} {size}\">\n");
        svg.Append(CultureInfo.InvariantCulture, $"<path fill=\"{Hex(ground)}\" d=\"M0 0h{size}v{size}H0z\"/>\n<path fill=\"{Hex(ink)}\" shape-rendering=\"crispEdges\" d=\"");
        foreach (var bar in bars) svg.Append(CultureInfo.InvariantCulture, $"M{bar.X} {bar.Y}h{bar.Width}v1h-{bar.Width}z");
        svg.Append("\"/>\n");
        if (logo is not null)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<image x=\"{logoPlace.X:0.###}\" y=\"{logoPlace.Y:0.###}\" width=\"{logoPlace.Width:0.###}\" height=\"{logoPlace.Height:0.###}\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,");
            svg.Append(Convert.ToBase64String(Encode(logo, new PngBitmapEncoder()))).Append("\"/>\n");
        }
        return svg.Append("</svg>\n").ToString();
    }

    private Drawing Draw()
    {
        var squares = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var shape = squares.Open())
        {
            foreach (var bar in bars)
            {
                shape.BeginFigure(new Point(bar.X, bar.Y), isFilled: true, isClosed: true);
                shape.PolyLineTo([new(bar.X + bar.Width, bar.Y), new(bar.X + bar.Width, bar.Y + 1), new(bar.X, bar.Y + 1)], isStroked: false, isSmoothJoin: false);
            }
        }
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(ground), null, new RectangleGeometry(new Rect(0, 0, code.Size, code.Size))));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(ink), null, squares));
        if (logo is not null) group.Children.Add(new ImageDrawing(logo, logoPlace));
        group.Freeze();
        return group;
    }

    private bool Shows(int x, int y) => code.IsDark(x, y) && !(
        x >= cleared.X && x < cleared.X + cleared.Width && y >= cleared.Y && y < cleared.Y + cleared.Height);

    // The logo sits in the middle, and the squares it would touch are left out whole
    private static (Rect Logo, Int32Rect Cleared) PlaceLogo(int size, double shape)
    {
        var longest = (size - 2 * QrCode.Margin) * LogoShare;
        var width = shape >= 1 ? longest : longest * shape;
        var height = shape >= 1 ? longest / shape : longest;
        var place = new Rect((size - width) / 2, (size - height) / 2, width, height);
        const double gap = 0.3;
        var left = (int)Math.Floor(place.Left - gap);
        var top = (int)Math.Floor(place.Top - gap);
        return (place, new Int32Rect(left, top, size - 2 * left, size - 2 * top));
    }

    private static byte[] Encode(BitmapSource picture, BitmapEncoder encoder)
    {
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = new MemoryStream();
        encoder.Save(file);
        return file.ToArray();
    }

    internal static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static double Brightness(Color color)
    {
        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        static double Channel(byte value) => value / 255.0 is var part && part <= 0.04045 ? part / 12.92 : Math.Pow((value / 255.0 + 0.055) / 1.055, 2.4);
    }
}
