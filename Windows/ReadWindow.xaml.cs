using System.Windows;

namespace QRCodeMaker.Windows;

/// <summary>Shows what a code says. Nothing in it is opened until the user asks for that.</summary>
public partial class ReadWindow : AppWindow
{
    private readonly Uri? link;

    internal ReadWindow(string text)
    {
        InitializeComponent();
        Found.Text = text;
        // Only web pages. A code can hold any address, and some of those start programs
        if (Uri.TryCreate(text.Trim(), UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
        {
            link = address;
            LinkButton.Visibility = Visibility.Visible;
        }
        Loaded += (_, _) => CopyButton.Focus();
    }

    /// <summary>Returns true when the text should go into a new code.</summary>
    public static bool Show(Window owner, string text) => new ReadWindow(text) { Owner = owner }.ShowDialog() == true;

    private void UseClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void CopyClick(object sender, RoutedEventArgs e) =>
        CopyButton.Content = MainWindow.TryClipboard(() => Clipboard.SetText(Found.Text)) ? "Copied" : "Try again";

    private void LinkClick(object sender, RoutedEventArgs e) => MainWindow.OpenPage(link!.AbsoluteUri);
}
