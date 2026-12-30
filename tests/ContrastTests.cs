using System.Text.RegularExpressions;
using System.Windows.Media;

namespace QRCodeMaker.Tests;

/// <summary>Holds the colors to WCAG 2.2 AA: 4.5 to 1 for text, and 3 to 1 for the edges of boxes and buttons.</summary>
public class ContrastTests
{
    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Everything_stands_out_enough(string theme)
    {
        var colors = Regex.Matches(File.ReadAllText(LanguageTests.Source("Themes", theme + ".xaml")), "x:Key=\"(\\w+)\" Color=\"(#\\w+)\"")
            .ToDictionary(m => m.Groups[1].Value, m => (Color)ColorConverter.ConvertFromString(m.Groups[2].Value));

        foreach (var text in new[] { "Ink", "Quiet", "Link" })
        {
            foreach (var ground in new[] { "Ground", "Side", "Picked", "Hover" }) AtLeast(4.5, text, ground);
        }
        foreach (var text in new[] { "Good", "Bad" }) AtLeast(4.5, text, "Ground");
        AtLeast(4.5, "OnStrong", "Strong");
        AtLeast(4.5, "OnStrong", "StrongHover");
        foreach (var ground in new[] { "Ground", "Side", "Picked" }) AtLeast(3, "FieldLine", ground);
        AtLeast(3, "SwitchOff", "Ground");

        void AtLeast(double least, string front, string back)
        {
            var (a, b) = (Light(colors[front]), Light(colors[back]));
            var ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            Assert.True(ratio >= least, $"{theme}: {front} on {back} is {ratio:0.00}, and needs {least}");
        }
    }

    private static double Light(Color color) => 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB;
}
