using System.Windows.Media;
using QRCoder;
using QRCoder.Exceptions;

namespace QRCodeMaker.Core;

/// <summary>The pattern of dark squares, with the four empty squares every code needs around it.</summary>
public sealed class QrCode
{
    public const int Margin = 4;
    private readonly QRCodeData data;

    private QrCode(QRCodeData data) => this.data = data;

    /// <summary>How many squares wide and high the code is, margin included.</summary>
    public int Size => data.ModuleMatrix.Count;

    public bool IsDark(int x, int y) => data.ModuleMatrix[y][x];

    /// <summary>A PNG file in two colors. Windows can make one too, but takes far longer over a large code.</summary>
    public byte[] ToPng(int pixelsPerSquare, Color ink, Color ground) =>
        new PngByteQRCode(data).GetGraphic(pixelsPerSquare, [ink.R, ink.G, ink.B], [ground.R, ground.G, ground.B]);

    /// <summary>Makes the code, or returns null when the text is too long for one.</summary>
    public static QrCode? TryMake(string text, bool withLogo)
    {
        // Every step down holds more text but survives less damage. A logo covers part of the
        // code, so it starts at the strongest one and never goes down to the weakest.
        QRCodeGenerator.ECCLevel[] levels = withLogo
            ? [QRCodeGenerator.ECCLevel.H, QRCodeGenerator.ECCLevel.Q, QRCodeGenerator.ECCLevel.M]
            : [QRCodeGenerator.ECCLevel.Q, QRCodeGenerator.ECCLevel.M, QRCodeGenerator.ECCLevel.L];
        foreach (var level in levels)
        {
            try
            {
                return new QrCode(QRCodeGenerator.GenerateQrCode(text, level));
            }
            catch (DataTooLongException)
            {
                // The next level holds more
            }
        }
        return null;
    }
}
