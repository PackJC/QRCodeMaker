using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QRCodeMaker.Core;

public static class Pictures
{
    public static string FileFilter => $"{Texts.Now["Pictures"]}|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|{Texts.Now["AllFiles"]}|*.*";

    /// <summary>Opens a picture without keeping its file locked, made smaller when it is larger than the limit.</summary>
    public static BitmapSource Load(string path, int longestSide)
    {
        try
        {
            using var file = File.OpenRead(path);
            var picture = BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            var ready = Fit(picture, longestSide);
            ready.Freeze();
            return ready;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or OverflowException or COMException or InvalidOperationException)
        {
            throw new InvalidDataException(Texts.Now["BadPictureText"], ex);
        }
    }

    public static BitmapSource Fit(BitmapSource picture, int longestSide)
    {
        var scale = (double)longestSide / Math.Max(picture.PixelWidth, picture.PixelHeight);
        return scale >= 1 ? picture : new TransformedBitmap(picture, new ScaleTransform(scale, scale));
    }
}
