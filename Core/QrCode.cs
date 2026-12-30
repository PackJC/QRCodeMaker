using QRCoder;
using QRCoder.Exceptions;

namespace QRCodeMaker.Core;

/// <summary>The pattern of dark squares, with the four empty squares every code needs around it.</summary>
public sealed class QrCode
{
    public const int Margin = 4;
    private readonly bool[,] dark;

    private QrCode(bool[,] dark) => this.dark = dark;

    /// <summary>How many squares wide and high the code is, margin included.</summary>
    public int Size => dark.GetLength(0);

    public bool IsDark(int x, int y) => dark[y, x];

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
                using var data = QRCodeGenerator.GenerateQrCode(text, level);
                var size = data.ModuleMatrix.Count;
                var dark = new bool[size, size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++) dark[y, x] = data.ModuleMatrix[y][x];
                }
                return new QrCode(dark);
            }
            catch (DataTooLongException)
            {
            }
        }
        return null;
    }
}
