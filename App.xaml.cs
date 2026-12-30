using System.Windows;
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
            MessageWindow.Show(MainWindow, "Something went wrong", error.Exception.Message, "OK");
            error.Handled = true;
        };

        var settings = Settings.Load(Path.Combine(Settings.AppFolder, "settings.json"));
        UseDark(settings.Dark);
        MainWindow = new MainWindow(new Maker(settings));
        MainWindow.Show();
    }

    public static void UseDark(bool dark)
    {
        Current.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"/QRCodeMaker;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };
    }
}
