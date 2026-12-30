using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QRCodeMaker.Core;

namespace QRCodeMaker.Windows;

public partial class MainWindow : AppWindow
{
    private readonly Maker maker;
    private string lastStatus = "";

    public MainWindow(Maker maker)
    {
        this.maker = maker;
        InitializeComponent();
        DataContext = maker;
        Width = Math.Clamp(maker.Settings.Width, MinWidth, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Clamp(maker.Settings.Height, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));

        PreviewKeyDown += PasteAnywhere;
        PreviewDragOver += DragPicture;
        PreviewDrop += DropPicture;
        // A maximized window reaches a few pixels past the edges of the screen
        StateChanged += (_, _) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        maker.PropertyChanged += (_, _) => AnnounceStatus();
        ShowTheme();
    }

    // Saving

    private void SaveClick(object sender, RoutedEventArgs e) => maker.Save();

    private void SaveAsClick(object sender, RoutedEventArgs e)
    {
        var picker = new SaveFileDialog
        {
            Title = "Save the QR code",
            FileName = maker.SuggestedName,
            InitialDirectory = Directory.Exists(maker.Folder) ? maker.Folder : "",
            Filter = "PNG picture|*.png|SVG drawing|*.svg|JPG picture|*.jpg",
            FilterIndex = (int)maker.FileType + 1,
            DefaultExt = maker.FileType.Extension(),
        };
        if (picker.ShowDialog(this) == true) maker.SaveAs(picker.FileName);
    }

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        if (maker.Picture is null) return;
        if (TryClipboard(() => Clipboard.SetImage(maker.Picture.ToBitmap()))) maker.Say("Copied. Paste it where you need it.", StatusKind.Good);
        else maker.Say("Another program is using the clipboard. Try again.", StatusKind.Bad);
    }

    private void ClearClick(object sender, RoutedEventArgs e) => maker.Clear();

    private void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        var folder = Path.GetDirectoryName(maker.SavedFile);
        if (Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        else MessageWindow.Show(this, "That folder is gone", $"{folder} doesn't exist anymore.", "OK");
    }

    // Settings

    private void FolderClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Choose where to save", InitialDirectory = Directory.Exists(maker.Folder) ? maker.Folder : "" };
        if (picker.ShowDialog(this) == true) maker.ChooseFolder(picker.FolderName);
    }

    private void InkClick(object sender, RoutedEventArgs e) => maker.Ink = ColorPicker.Pick(this, maker.Ink) ?? maker.Ink;
    private void GroundClick(object sender, RoutedEventArgs e) => maker.Ground = ColorPicker.Pick(this, maker.Ground) ?? maker.Ground;

    private void LogoClick(object sender, RoutedEventArgs e)
    {
        if (maker.HasLogo)
        {
            maker.RemoveLogo();
            return;
        }
        var picker = new OpenFileDialog { Title = "Choose a logo", Filter = Pictures.FileFilter };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            maker.SetLogo(picker.FileName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageWindow.Show(this, "Couldn't open that picture", ex.Message, "OK");
        }
    }

    // Reading a code

    private async void ReadClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a picture of a QR code", Filter = Pictures.FileFilter };
        if (picker.ShowDialog(this) == true) await ReadAsync(() => Pictures.Load(picker.FileName, QrReader.LargestSide));
    }

    private void DragPicture(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = ReadButton.IsEnabled ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void DropPicture(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        e.Handled = true;
        await ReadAsync(() => Pictures.Load(files[0], QrReader.LargestSide));
    }

    // Pasting works wherever the cursor is: a picture gets read, and text goes into the text box
    private async void PasteAnywhere(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control) return;
        string? text = null, file = null;
        BitmapSource? picture = null;
        TryClipboard(() =>
        {
            if (Clipboard.ContainsText()) text = Clipboard.GetText();
            else if (Clipboard.ContainsFileDropList()) file = Clipboard.GetFileDropList()[0];
            else if (Clipboard.ContainsImage()) picture = Clipboard.GetImage();
        });
        if (text is not null)
        {
            if (Keyboard.FocusedElement is TextBox) return; // the box does this itself
            e.Handled = true;
            maker.Kind = ContentKind.Text;
            maker.Text = text;
        }
        else if (file is not null)
        {
            e.Handled = true;
            await ReadAsync(() => Pictures.Load(file, QrReader.LargestSide));
        }
        else if (picture is not null)
        {
            e.Handled = true;
            // Windows often marks a copied picture as fully see-through, though it isn't
            var solid = new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0);
            solid.Freeze();
            await ReadAsync(() => solid);
        }
    }

    private async Task ReadAsync(Func<BitmapSource> open)
    {
        if (!ReadButton.IsEnabled) return;
        ReadButton.IsEnabled = false;
        ReadText.Text = "Reading…";
        string? found = null, problem = null;
        try
        {
            found = await Task.Run(() => QrReader.Read(open()));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            problem = ex.Message;
        }
        finally
        {
            ReadText.Text = "Read a QR code";
            ReadButton.IsEnabled = true;
        }

        if (problem is not null) MessageWindow.Show(this, "Couldn't open that picture", problem, "OK");
        else if (found is null) MessageWindow.Show(this, "No QR code found", "Try a sharper picture with the whole code in it.", "OK");
        else if (ReadWindow.Show(this, found))
        {
            maker.Kind = ContentKind.Text;
            maker.Text = found;
        }
    }

    /// <summary>Returns false when another program is using the clipboard.</summary>
    internal static bool TryClipboard(Action use)
    {
        try
        {
            use();
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    // The rest of the window

    private void ThemeClick(object sender, RoutedEventArgs e)
    {
        maker.Settings.Dark = !maker.Settings.Dark;
        maker.Settings.Save();
        App.UseDark(maker.Settings.Dark);
        ShowTheme();
    }

    private void ShowTheme()
    {
        ThemeText.Text = maker.Settings.Dark ? "Light mode" : "Dark mode";
        ThemeIcon.Data = (Geometry)FindResource(maker.Settings.Dark ? "IconSun" : "IconMoon");
    }

    private async void UpdateClick(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateText.Text = "Checking…";
        try
        {
            if (await Updates.FindNewerAsync() is { } newer)
            {
                if (MessageWindow.Show(this, $"Version {newer} is ready", "You can download it from the project's page on GitHub.", "Open the page", "Not now"))
                {
                    OpenPage(Updates.ProjectPage + "/releases/latest");
                }
            }
            else MessageWindow.Show(this, "You're up to date", $"Version {Updates.Current.ToString(3)} is the newest one.", "OK");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            MessageWindow.Show(this, "Couldn't check for updates", "GitHub didn't answer. Check your internet connection and try again.", "OK");
        }
        finally
        {
            UpdateText.Text = "Check for updates";
            UpdateButton.IsEnabled = true;
        }
    }

    private void AboutClick(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    internal static void OpenPage(string address) => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    // Tells screen readers when the line at the bottom changes
    private void AnnounceStatus()
    {
        if (lastStatus == maker.StatusText) return;
        lastStatus = maker.StatusText;
        UIElementAutomationPeer.FromElement(StatusLine)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        maker.Settings.Width = RestoreBounds is { IsEmpty: false } size ? size.Width : Width;
        maker.Settings.Height = RestoreBounds is { IsEmpty: false } same ? same.Height : Height;
        maker.Settings.Save();
    }
}
