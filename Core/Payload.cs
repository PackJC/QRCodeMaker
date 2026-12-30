using System.Globalization;
using System.Text;

namespace QRCodeMaker.Core;

/// <summary>What goes into a code: the text itself and a name for its file, or what still has to be filled in.</summary>
public sealed record Payload(string? Text, string Name, string? Missing = null)
{
    private static Payload Need(string what) => new(null, "", what);

    public static Payload FromText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Need("Type something to make a code");
        // A Wi-Fi code holds the password, which must not end up in a file name
        var name = text.TrimStart().StartsWith("WIFI:", StringComparison.OrdinalIgnoreCase) ? "Wi-Fi" : WithoutScheme(text.Trim());
        return new(text, name);
    }

    public static Payload Wifi(string network, string password, WifiSecurity security, bool hidden)
    {
        if (network.Length == 0) return Need("Type the network's name");
        var open = security == WifiSecurity.None;
        if (!open && password.Length == 0) return Need("Type the network's password");
        var kind = security switch { WifiSecurity.Wpa => "WPA", WifiSecurity.Wep => "WEP", _ => "nopass" };
        return new($"WIFI:T:{kind};S:{Escape(network)};{(open ? "" : $"P:{Escape(password)};")}{(hidden ? "H:true;" : "")};", "Wi-Fi " + network);

        static string Escape(string value) => Backslash(value, "\\;,:\"");
    }

    public static Payload Contact(string first, string last, string phone, string email, string company)
    {
        (first, last, phone, email, company) = (first.Trim(), last.Trim(), phone.Trim(), email.Trim(), company.Trim());
        var name = $"{first} {last}".Trim();
        if (name.Length == 0) name = company;
        if (name.Length == 0) return Need("Type a name");

        var card = new List<string> { "BEGIN:VCARD", "VERSION:3.0", $"N:{EscapeLine(last)};{EscapeLine(first)};;;", "FN:" + EscapeLine(name) };
        if (company.Length > 0) card.Add("ORG:" + EscapeLine(company));
        if (phone.Length > 0) card.Add("TEL:" + EscapeLine(phone));
        if (email.Length > 0) card.Add("EMAIL:" + EscapeLine(email));
        card.Add("END:VCARD");
        return new(string.Join("\r\n", card), name);
    }

    public static Payload Email(string to, string subject, string body)
    {
        to = to.Trim();
        if (to.Length == 0) return Need("Type an email address");
        if (to.IndexOf('@') is not (> 0 and var at) || at == to.Length - 1 || to.Any(char.IsWhiteSpace)) return Need("That email address isn't complete");
        var extras = new List<string>();
        if (subject.Length > 0) extras.Add("subject=" + Uri.EscapeDataString(subject));
        if (body.Length > 0) extras.Add("body=" + Uri.EscapeDataString(body.ReplaceLineEndings("\r\n")));
        var address = Uri.EscapeDataString(to).Replace("%40", "@");
        return new($"mailto:{address}{(extras.Count > 0 ? "?" + string.Join('&', extras) : "")}", "Email " + to);
    }

    public static Payload Phone(string number) =>
        number.Trim().Length == 0 ? Need("Type a phone number")
        : Dialled(number) is { } clean ? new("TEL:" + clean, "Call " + clean)
        : Need("That phone number isn't clear");

    public static Payload Message(string number, string message) =>
        number.Trim().Length == 0 ? Need("Type a phone number")
        : Dialled(number) is { } clean ? new($"SMSTO:{clean}:{message}", "Message " + clean)
        : Need("That phone number isn't clear");

    public static Payload Event(string title, string startDate, string startTime, string endDate, string endTime, string place, string notes, CultureInfo culture)
    {
        title = title.Trim();
        if (title.Length == 0) return Need("Type the event's name");
        if (startDate.Trim().Length == 0) return Need("Type the day it starts");
        if (!TryDay(startDate, culture, out var firstDay)) return Need($"Write the start day like {Example(culture)}");
        if (!TryTime(startTime, culture, out var from)) return Need($"Write the start time like {ExampleTime(culture)}");
        var lastDay = firstDay;
        if (endDate.Trim().Length > 0 && !TryDay(endDate, culture, out lastDay)) return Need($"Write the end day like {Example(culture)}");
        if (!TryTime(endTime, culture, out var to)) return Need($"Write the end time like {ExampleTime(culture)}");
        if (from is null && to is not null) return Need("Type the time it starts");

        var lines = new List<string> { "BEGIN:VEVENT", "SUMMARY:" + EscapeLine(title) };
        if (from is { } start)
        {
            var begins = firstDay.ToDateTime(start);
            lines.Add("DTSTART:" + Stamp(begins));
            if (to is null && lastDay != firstDay) return Need("Type the time it ends");
            if (to is { } end)
            {
                var ends = lastDay.ToDateTime(end);
                if (ends < begins) return Need("It ends before it starts");
                lines.Add("DTEND:" + Stamp(ends));
            }
        }
        else
        {
            if (lastDay < firstDay) return Need("It ends before it starts");
            // Whole days. The end is the first day after it, as calendars expect
            lines.Add("DTSTART;VALUE=DATE:" + Day(firstDay));
            lines.Add("DTEND;VALUE=DATE:" + Day(lastDay == DateOnly.MaxValue ? lastDay : lastDay.AddDays(1)));
        }
        if (place.Trim().Length > 0) lines.Add("LOCATION:" + EscapeLine(place.Trim()));
        if (notes.Trim().Length > 0) lines.Add("DESCRIPTION:" + EscapeLine(notes.Trim()));
        lines.Add("END:VEVENT");
        return new(string.Join("\r\n", lines), title);

        static string Stamp(DateTime moment) => moment.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
        static string Day(DateOnly day) => day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    public static Payload Location(string coordinates)
    {
        if (coordinates.Trim().Length == 0) return Need("Type the coordinates");
        var parts = coordinates.Trim().Trim('(', ')').Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !TryDegrees(parts[0], 90, out var latitude) || !TryDegrees(parts[1], 180, out var longitude))
        {
            return Need("Write the coordinates like 35.6532, -83.5070");
        }
        return new($"geo:{latitude},{longitude}", $"Location {latitude}, {longitude}");

        static bool TryDegrees(string text, double most, out string clean)
        {
            var fine = double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var degrees) && Math.Abs(degrees) <= most;
            clean = degrees.ToString("0.########", CultureInfo.InvariantCulture);
            return fine;
        }
    }

    public static string Example(CultureInfo culture) => new DateOnly(DateTime.Today.Year, 12, 31).ToString("d", culture);
    public static string ExampleTime(CultureInfo culture) => new TimeOnly(18, 30).ToString("t", culture);

    private static bool TryDay(string text, CultureInfo culture, out DateOnly day) =>
        DateOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out day)
        || DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    // No time at all is fine too: the event then takes the whole day
    private static bool TryTime(string text, CultureInfo culture, out TimeOnly? time)
    {
        time = null;
        if (text.Trim().Length == 0) return true;
        if (!TimeOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed)
            && !TimeOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out parsed)) return false;
        time = parsed;
        return true;
    }

    private static string? Dialled(string number)
    {
        var clean = new StringBuilder();
        foreach (var c in number.Trim())
        {
            if (char.IsAsciiDigit(c) || c is '*' or '#' || (c == '+' && clean.Length == 0)) clean.Append(c);
            else if (c is not (' ' or '-' or '(' or ')' or '.' or '/' or '\u00A0')) return null;
        }
        return clean.ToString().Any(char.IsAsciiDigit) ? clean.ToString() : null;
    }

    // Contacts and events are written line by line, so a new line inside a value needs its own mark
    private static string EscapeLine(string value) => Backslash(value.ReplaceLineEndings("\n"), "\\;,").Replace("\n", "\\n");

    private static string Backslash(string value, string special)
    {
        var result = new StringBuilder();
        foreach (var c in value)
        {
            if (special.Contains(c)) result.Append('\\');
            result.Append(c);
        }
        return result.ToString();
    }

    private static string WithoutScheme(string text)
    {
        foreach (var start in (string[])["https://www.", "http://www.", "https://", "http://"])
        {
            if (text.StartsWith(start, StringComparison.OrdinalIgnoreCase) && text.Length > start.Length) return text[start.Length..].TrimEnd('/');
        }
        return text;
    }
}

public enum WifiSecurity { Wpa, Wep, None }
