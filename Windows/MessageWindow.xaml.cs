using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace QRCodeMaker.Windows;

/// <summary>A short message or question in the app's own look.</summary>
public partial class MessageWindow : AppWindow
{
    internal MessageWindow(string heading, string body, string yes, string? no)
    {
        InitializeComponent();
        Title = Heading.Text = heading;
        Body.Text = body;
        YesButton.Content = yes;
        NoButton.Content = no;
        if (no is null)
        {
            NoButton.Visibility = Visibility.Collapsed;
            YesButton.IsCancel = true;
        }
        FocusManager.SetFocusedElement(this, YesButton);
        AutomationProperties.SetHelpText(YesButton, body); // read out together with the button
    }

    /// <summary>Returns true when the main button was chosen.</summary>
    public static bool Show(Window? owner, string heading, string body, string yes, string? no = null)
    {
        var window = new MessageWindow(heading, body, yes, no);
        if (owner is { IsLoaded: true }) window.Owner = owner;
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window.ShowDialog() == true;
    }

    private void YesClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
