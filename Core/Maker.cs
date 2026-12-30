using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QRCodeMaker.Core;

public enum ContentKind { Text, Wifi, Contact, Email, Phone, Message, Event, Location }

public enum StatusKind { Quiet, Good, Bad }

/// <summary>Everything the main window shows. The code is remade whenever something in it changes.</summary>
public sealed class Maker : INotifyPropertyChanged
{
    private readonly CultureInfo culture;
    private readonly Dictionary<string, string> fields = [];
    private Payload payload = new(null, "");
    private ContentKind kind;
    private WifiSecurity security;
    private bool hidden;
    private Color ink = Colors.Black;
    private Color ground = Colors.White;
    private BitmapSource? logo;
    private Phrase status = new("Ready");

    public Maker(Settings settings, CultureInfo? culture = null)
    {
        Settings = settings;
        this.culture = culture ?? CultureInfo.CurrentCulture;
        Remake();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Settings Settings { get; }

    public ContentKind Kind { get => kind; set => Change(ref kind, value); }

    public string Text { get => Field(); set => SetField(value); }
    public string WifiName { get => Field(); set => SetField(value); }
    public string WifiPassword { get => Field(); set => SetField(value); }
    public WifiSecurity Security { get => security; set => Change(ref security, value); }
    public bool Hidden { get => hidden; set => Change(ref hidden, value); }
    public string FirstName { get => Field(); set => SetField(value); }
    public string LastName { get => Field(); set => SetField(value); }
    public string ContactPhone { get => Field(); set => SetField(value); }
    public string ContactEmail { get => Field(); set => SetField(value); }
    public string Company { get => Field(); set => SetField(value); }
    public string EmailTo { get => Field(); set => SetField(value); }
    public string EmailSubject { get => Field(); set => SetField(value); }
    public string EmailBody { get => Field(); set => SetField(value); }
    public string PhoneNumber { get => Field(); set => SetField(value); }
    public string MessageNumber { get => Field(); set => SetField(value); }
    public string MessageText { get => Field(); set => SetField(value); }
    public string EventTitle { get => Field(); set => SetField(value); }
    public string StartDate { get => Field(); set => SetField(value); }
    public string StartTime { get => Field(); set => SetField(value); }
    public string EndDate { get => Field(); set => SetField(value); }
    public string EndTime { get => Field(); set => SetField(value); }
    public string Place { get => Field(); set => SetField(value); }
    public string Notes { get => Field(); set => SetField(value); }
    public string Coordinates { get => Field(); set => SetField(value); }

    public string DayHint => Payload.ExampleDay(culture);
    public string TimeHint => Payload.ExampleTime(culture);
    public bool NeedsPassword => security != WifiSecurity.None;

    public Color Ink { get => ink; set => Change(ref ink, value); }
    public Color Ground { get => ground; set => Change(ref ground, value); }
    /// <summary>Tells screen readers which color it is now.</summary>
    public string InkName => QrPicture.Hex(ink);
    public string GroundName => QrPicture.Hex(ground);
    public string? LogoName { get; private set; }
    public bool HasLogo => logo is not null;

    public FileType FileType
    {
        get => Settings.FileType;
        set
        {
            if (Settings.FileType == value) return;
            Settings.FileType = value;
            Settings.Save();
            Raise(nameof(FileType));
        }
    }

    public string Folder => Settings.Folder;
    public string FolderName => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder)) is { Length: > 0 } name ? name : Folder;

    public QrPicture? Picture { get; private set; }
    public DrawingImage? Preview { get; private set; }
    public bool HasCode => Picture is not null;
    public bool IsEmpty => Picture is null;
    public string SuggestedName => FileNames.For(Texts.Now["FileName"], payload.Name);

    public string StatusText => status.ToString();
    public StatusKind Status { get; private set; }

    /// <summary>The last file that was saved. Only set while the line at the bottom is about that file.</summary>
    public string? SavedFile { get; private set; }
    public bool HasSaved => SavedFile is not null;

    public void ChooseFolder(string folder)
    {
        Settings.Folder = folder;
        Settings.Save();
        Raise(nameof(Folder));
        Raise(nameof(FolderName));
    }

    public void SetLogo(string path)
    {
        logo = Pictures.Load(path, 1024);
        LogoName = Path.GetFileName(path);
        LogoChanged();
    }

    public void RemoveLogo()
    {
        logo = null;
        LogoName = null;
        LogoChanged();
    }

    /// <summary>Saves into the chosen folder under a name made from what the code holds.</summary>
    public void Save()
    {
        if (Picture is null) return;
        Try(() => SavedAs(FileNames.SaveNew(Folder, SuggestedName, FileType.Extension(), Picture.ToFile(FileType))));
    }

    /// <summary>Saves under a name the user picked, where Windows has already asked about replacing a file.</summary>
    public void SaveAs(string path)
    {
        if (Picture is null) return;
        var type = FileTypes.FromName(path);
        if (type is null) path += "." + FileType.Extension();
        Try(() =>
        {
            FileNames.WriteWhole(path, Picture.ToFile(type ?? FileType), replace: true);
            SavedAs(path);
        });
    }

    public void Say(Phrase text, StatusKind kind)
    {
        SavedFile = null;
        (status, Status) = (text, kind);
        RaiseStatus();
    }

    /// <summary>Back to how the window looks when it opens. The folder and file type stay.</summary>
    public void Clear()
    {
        fields.Clear();
        (security, hidden, ink, ground, logo, LogoName) = (WifiSecurity.Wpa, false, Colors.Black, Colors.White, null, null);
        Remake();
        Raise(""); // everything
    }

    /// <summary>Shows everything once more, after the language was changed.</summary>
    public void ShowAgain()
    {
        payload = Fill(); // its name is in the old language
        Raise("");
    }

    private void SavedAs(string path)
    {
        Say(new("SavedAs", Path.GetFileName(path)), StatusKind.Good);
        SavedFile = path;
        RaiseStatus();
    }

    private void Try(Action save)
    {
        try
        {
            save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Say(ex switch
            {
                DirectoryNotFoundException => new("NoFolder"),
                UnauthorizedAccessException => new("NoAccess"),
                _ => new Phrase("NotSaved", ex.Message),
            }, StatusKind.Bad);
        }
    }

    private Payload Fill() => kind switch
    {
        ContentKind.Wifi => Payload.Wifi(WifiName, WifiPassword, security, hidden),
        ContentKind.Contact => Payload.Contact(FirstName, LastName, ContactPhone, ContactEmail, Company),
        ContentKind.Email => Payload.Email(EmailTo, EmailSubject, EmailBody),
        ContentKind.Phone => Payload.Phone(PhoneNumber),
        ContentKind.Message => Payload.Message(MessageNumber, MessageText),
        ContentKind.Event => Payload.Event(EventTitle, StartDate, StartTime, EndDate, EndTime, Place, Notes, culture),
        ContentKind.Location => Payload.Location(Coordinates),
        _ => Payload.FromText(Text),
    };

    private void Remake()
    {
        payload = Fill();
        var code = payload.Text is { } text ? QrCode.TryMake(text, HasLogo) : null;
        Picture = code is null ? null : new QrPicture(code, ink, ground, logo);
        Preview = Picture is null ? null : new DrawingImage(Picture.Drawing);
        Preview?.Freeze();
        Raise(nameof(Preview));
        Raise(nameof(HasCode));
        Raise(nameof(IsEmpty));

        if (payload.Missing is { } missing) Say(missing, StatusKind.Quiet);
        else if (code is null) Say(new(HasLogo ? "TooLongWithLogo" : "TooLong"), StatusKind.Bad);
        else if (!QrPicture.IsEasyToScan(ink, ground)) Say(new("PoorColors"), StatusKind.Bad);
        else Say(new("Ready"), StatusKind.Quiet);
    }

    private string Field([CallerMemberName] string name = "") => fields.GetValueOrDefault(name, "");

    private void SetField(string value, [CallerMemberName] string name = "")
    {
        if (Field(name) == value) return;
        fields[name] = value;
        Raise(name);
        Remake();
    }

    private void Change<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
        if (name == nameof(Security)) Raise(nameof(NeedsPassword));
        if (name is nameof(Ink) or nameof(Ground)) Raise(name + "Name");
        Remake();
    }

    private void LogoChanged()
    {
        Raise(nameof(LogoName));
        Raise(nameof(HasLogo));
        Remake();
    }

    private void RaiseStatus()
    {
        Raise(nameof(SavedFile));
        Raise(nameof(HasSaved));
        Raise(nameof(Status));
        Raise(nameof(StatusText));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
