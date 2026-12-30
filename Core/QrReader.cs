using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZXing;
using ZXing.Common;

namespace QRCodeMaker.Core;

public static class QrReader
{
    public const int LargestSide = 3000;

    /// <summary>Returns what the code in the picture says, or null when there is no readable code in it.</summary>
    public static string? Read(BitmapSource picture)
    {
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true, TryInverted = true },
        };
        // Most codes are found at the first size, which is quick to search and evens out noise.
        // The whole picture helps with small codes, and the smallest size with blurry ones.
        var longest = Math.Max(picture.PixelWidth, picture.PixelHeight);
        foreach (var side in (int[])[1200, LargestSide, 600])
        {
            if (side < LargestSide && longest <= side) continue;
            var pixels = new FormatConvertedBitmap(Pictures.Fit(picture, side), PixelFormats.Bgra32, null, 0);
            var (width, height) = (pixels.PixelWidth, pixels.PixelHeight);
            var bytes = new byte[width * height * 4];
            pixels.CopyPixels(bytes, width * 4, 0);
            if (reader.Decode(bytes, width, height, RGBLuminanceSource.BitmapFormat.BGRA32)?.Text is { Length: > 0 } text) return text;
        }
        return null;
    }
}
