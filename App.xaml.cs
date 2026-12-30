using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCodeMaker.Core;
using QRCodeMaker.Windows;

namespace QRCodeMaker;

public partial class App : Application
{
    // The installer looks for this, so it can ask to close the app before replacing or removing it
    private Mutex? running;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        running = new Mutex(false, "QRCodeMaker-running");
        DispatcherUnhandledException += (_, error) =>
        {
            MessageWindow.Show(MainWindow, Texts.Of("WentWrong"), error.Exception.Message, Texts.Of("Ok"));
            error.Handled = true;
        };

        var settings = Settings.Load(Path.Combine(Settings.AppFolder, "settings.json"));
        UseLanguage(settings.Language);
        UseDark(settings.Dark);
        SystemParameters.StaticPropertyChanged += (_, change) =>
        {
            if (change.PropertyName != nameof(SystemParameters.HighContrast)) return;
            UseDark(settings.Dark);
            (MainWindow as MainWindow)?.ShowTheme();
        };
        MainWindow = new MainWindow(new Maker(settings));
        MainWindow.Show();
    }

    /// <summary>Null follows Windows.</summary>
    public static void UseLanguage(string? code)
    {
        Texts.Now.Use(code);
        // Without this, Chinese could be drawn with Japanese characters
        var extra = Texts.Now.Code switch { "zh" => ", Microsoft YaHei UI", "ja" => ", Yu Gothic UI", "ko" => ", Malgun Gothic", "hi" => ", Nirmala UI", _ => "" };
        Current.Resources["TextFont"] = new FontFamily("Segoe UI Variable Text, Segoe UI" + extra);
        Current.Resources["TitleFont"] = new FontFamily("Segoe UI Variable Display, Segoe UI" + extra);
    }

    /// <summary>A contrast theme in Windows goes before light and dark.</summary>
    public static void UseDark(bool dark)
    {
        var contrast = SystemParameters.HighContrast;
        var theme = new ResourceDictionary { Source = new Uri($"/QRCodeMaker;component/Themes/{(contrast ? "Contrast" : dark ? "Dark" : "Light")}.xaml", UriKind.Relative) };
        var ground = SystemColors.WindowColor;
        var needsLightLogo = contrast ? ground.R + ground.G + ground.B < 384 : dark;
        theme["CompanyLogo"] = new BitmapImage(new Uri($"pack://application:,,,/QRCodeMaker;component/Images/smoky-mountain-software{(needsLightLogo ? "-dark" : "")}.png"));
        Current.Resources.MergedDictionaries[0] = theme;
    }
}
