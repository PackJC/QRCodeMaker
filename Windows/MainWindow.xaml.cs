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
    // The buttons stay on meanwhile, because turning one off would take the keyboard focus away from it
    private bool isReading, isChecking;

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
        maker.PropertyChanged += (_, change) => { if (change.PropertyName is nameof(Maker.StatusText) or "") AnnounceStatus(); };
        ShowTheme();
    }

    // Saving

    private void SaveClick(object sender, RoutedEventArgs e) => maker.Save();

    private void SaveAsClick(object sender, RoutedEventArgs e)
    {
        var picker = new SaveFileDialog
        {
            Title = Texts.Of("SaveAsTitle"),
            FileName = maker.SuggestedName,
            InitialDirectory = Directory.Exists(maker.Folder) ? maker.Folder : "",
            Filter = "PNG|*.png|SVG|*.svg|JPG|*.jpg",
            FilterIndex = (int)maker.FileType + 1,
            DefaultExt = maker.FileType.Extension(),
        };
        if (picker.ShowDialog(this) == true) maker.SaveAs(picker.FileName);
    }

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        if (maker.Picture is null) return;
        if (TryClipboard(() => Clipboard.SetImage(maker.Picture.ToBitmap()))) maker.Say(new("PictureCopied"), StatusKind.Good);
        else maker.Say(new("ClipboardBusy"), StatusKind.Bad);
    }

    private void ClearClick(object sender, RoutedEventArgs e) => maker.Clear();

    private void OpenFolderClick(object sender, RoutedEventArgs e)
    {
        var folder = Path.GetDirectoryName(maker.SavedFile);
        if (Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        else MessageWindow.Show(this, Texts.Of("FolderGoneTitle"), Texts.Of("FolderGoneText", folder), Texts.Of("Ok"));
    }

    // Settings

    private void FolderClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = Texts.Of("ChooseFolder"), InitialDirectory = Directory.Exists(maker.Folder) ? maker.Folder : "" };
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
        var picker = new OpenFileDialog { Title = Texts.Of("ChooseLogo"), Filter = Pictures.FileFilter };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            maker.SetLogo(picker.FileName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageWindow.Show(this, Texts.Of("BadPictureTitle"), ex.Message, Texts.Of("Ok"));
        }
    }

    // Reading a code

    private async void ReadClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = Texts.Of("ChoosePicture"), Filter = Pictures.FileFilter };
        if (picker.ShowDialog(this) == true) await ReadAsync(() => Pictures.Load(picker.FileName, QrReader.LargestSide));
    }

    private void DragPicture(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = isReading ? DragDropEffects.None : DragDropEffects.Copy;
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
        if (isReading) return;
        isReading = true;
        TextExtension.Set(ReadText, TextBlock.TextProperty, "Reading");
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
            TextExtension.Set(ReadText, TextBlock.TextProperty, "ReadCode");
            isReading = false;
        }

        if (problem is not null) MessageWindow.Show(this, Texts.Of("BadPictureTitle"), problem, Texts.Of("Ok"));
        else if (found is null) MessageWindow.Show(this, Texts.Of("NoCodeTitle"), Texts.Of("NoCodeText"), Texts.Of("Ok"));
        else if (ReadResultWindow.Show(this, found))
        {
            maker.Kind = ContentKind.Text;
            maker.Text = found;
            UpdateLayout(); // the box may have been hidden until now
            Forms.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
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

    private void LanguageClick(object sender, RoutedEventArgs e)
    {
        LanguageChoices.ItemsSource ??= Texts.Languages;
        LanguageList.IsOpen = true;
    }

    private void LanguageListOpened(object? sender, EventArgs e)
    {
        LanguageChoices.UpdateLayout();
        for (var i = 0; i < Texts.Languages.Count; i++)
        {
            var choice = (RadioButton)VisualTreeHelper.GetChild(LanguageChoices.ItemContainerGenerator.ContainerFromIndex(i), 0);
            choice.IsChecked = Texts.Languages[i].Code == Texts.Now.Code;
            if (choice.IsChecked == true) choice.Focus();
        }
    }

    private void LanguageListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        CloseLanguageList();
        e.Handled = true;
    }

    // Screen readers choose without a click, so this listens to the choice itself
    private void LanguageChosen(object sender, RoutedEventArgs e)
    {
        var chosen = ((Language)((FrameworkElement)sender).DataContext).Code;
        if (chosen == Texts.Now.Code) return; // only the list marking the current language as it opens
        maker.Settings.Language = chosen;
        maker.Settings.Save();
        App.UseLanguage(chosen);
        FollowLanguage();
        maker.ShowAgain();
        CloseLanguageList();
    }

    private void LanguageClicked(object sender, RoutedEventArgs e) => CloseLanguageList();

    private void CloseLanguageList()
    {
        LanguageList.IsOpen = false;
        LanguageButton.Focus();
    }

    internal void ShowTheme()
    {
        ThemeButton.Visibility = SystemParameters.HighContrast ? Visibility.Collapsed : Visibility.Visible; // Windows picks the colors then
        TextExtension.Set(ThemeText, TextBlock.TextProperty, maker.Settings.Dark ? "LightMode" : "DarkMode");
        ThemeIcon.Data = (Geometry)FindResource(maker.Settings.Dark ? "IconSun" : "IconMoon");
    }

    private async void UpdateClick(object sender, RoutedEventArgs e)
    {
        if (isChecking) return;
        isChecking = true;
        TextExtension.Set(UpdateText, TextBlock.TextProperty, "Checking");
        try
        {
            if (await Updates.FindNewerAsync() is { } newer)
            {
                if (MessageWindow.Show(this, Texts.Of("UpdateTitle", newer), Texts.Of("UpdateText"), Texts.Of("OpenPage"), Texts.Of("NotNow")))
                {
                    OpenPage(Updates.ProjectPage + "/releases/latest");
                }
            }
            else MessageWindow.Show(this, Texts.Of("UpToDateTitle"), Texts.Of("UpToDateText", Updates.Current.ToString(3)), Texts.Of("Ok"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            MessageWindow.Show(this, Texts.Of("UpdateFailedTitle"), Texts.Of("UpdateFailedText"), Texts.Of("Ok"));
        }
        finally
        {
            TextExtension.Set(UpdateText, TextBlock.TextProperty, "CheckUpdates");
            isChecking = false;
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
        var size = RestoreBounds is { IsEmpty: false } normal ? normal.Size : new Size(Width, Height);
        (maker.Settings.Width, maker.Settings.Height) = (size.Width, size.Height);
        maker.Settings.Save();
    }
}
