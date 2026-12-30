using System.Windows;
using System.Windows.Input;
using QRCodeMaker.Core;

namespace QRCodeMaker.Windows;

/// <summary>Shows what a code says. Nothing in it is opened until the user asks for that.</summary>
public partial class ReadResultWindow : AppWindow
{
    private readonly Uri? link;

    internal ReadResultWindow(string text)
    {
        InitializeComponent();
        FoundText.Text = text;
        // Only web pages. A code can hold any address, and some of those start programs
        if (Uri.TryCreate(text.Trim(), UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
        {
            link = address;
            LinkButton.Visibility = Visibility.Visible;
        }
        FoundText.FlowDirection = Texts.RunsRightToLeft(text) == true ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        FocusManager.SetFocusedElement(this, CopyButton);
    }

    /// <summary>Returns true when the text should go into a new code.</summary>
    public static bool Show(Window owner, string text) => new ReadResultWindow(text) { Owner = owner }.ShowDialog() == true;

    private void UseClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void CopyClick(object sender, RoutedEventArgs e) =>
        CopyButton.Content = MainWindow.TryClipboard(() => Clipboard.SetText(FoundText.Text)) ? Texts.Of("Copied") : Texts.Of("TryAgain");

    private void LinkClick(object sender, RoutedEventArgs e) => MainWindow.OpenPage(link!.AbsoluteUri);
}
