using System.Globalization;
using QRCodeMaker.Core;

namespace QRCodeMaker.Tests;

public class PayloadTests
{
    private static readonly CultureInfo American = new("en-US");
    private static readonly CultureInfo German = new("de-DE");

    private static Payload Event(string title = "Party", string startDate = "12/31/2026", string startTime = "", string endDate = "", string endTime = "", string place = "", string notes = "", CultureInfo? culture = null) =>
        Payload.Event(title, startDate, startTime, endDate, endTime, place, notes, culture ?? American);

    [Fact]
    public void Text_goes_in_exactly_as_typed() => Assert.Equal("  two\nlines ", Payload.FromText("  two\nlines ").Text);

    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    public void Empty_text_makes_no_code(string text) => Assert.Null(Payload.FromText(text).Text);

    [Theory]
    [InlineData("https://www.example.com/", "example.com")]
    [InlineData("http://example.com/a", "example.com/a")]
    [InlineData("https://", "https://")]
    public void Links_give_short_names(string link, string name) => Assert.Equal(name, Payload.FromText(link).Name);

    [Fact]
    public void Wifi_marks_special_characters() =>
        Assert.Equal(@"WIFI:T:WPA;S:Caf\; \""One\"";P:a\\b\:c\,d;;", Payload.Wifi("Caf; \"One\"", @"a\b:c,d", WifiSecurity.Wpa, false).Text);

    [Fact]
    public void Wifi_kinds_match_the_old_presets()
    {
        Assert.Equal("WIFI:T:WEP;S:Net;P:pw;;", Payload.Wifi("Net", "pw", WifiSecurity.Wep, false).Text);
        Assert.Equal("WIFI:T:WPA;S:Net;P:pw;H:true;;", Payload.Wifi("Net", "pw", WifiSecurity.Wpa, true).Text);
        Assert.Equal("WIFI:T:nopass;S:Net;;", Payload.Wifi("Net", "left over", WifiSecurity.None, false).Text);
    }

    [Fact]
    public void Wifi_needs_a_name_and_password()
    {
        Assert.Null(Payload.Wifi("", "pw", WifiSecurity.Wpa, false).Text);
        Assert.Null(Payload.Wifi("Net", "", WifiSecurity.Wpa, false).Text);
    }

    [Fact]
    public void A_wifi_password_never_ends_up_in_the_file_name()
    {
        Assert.Equal("Wi-Fi Net", Payload.Wifi("Net", "secret", WifiSecurity.Wpa, false).Name);
        Assert.DoesNotContain("secret", Payload.FromText("wifi:T:WPA;S:Net;P:secret;;").Name);
    }

    [Fact]
    public void Contact_is_a_whole_card() =>
        Assert.Equal("BEGIN:VCARD\r\nVERSION:3.0\r\nN:Doe\\, Jr;Jane;;;\r\nFN:Jane Doe\\, Jr\r\nORG:Smoky\\; Co\r\nTEL:865 555 0100\r\nEMAIL:jane@example.com\r\nEND:VCARD",
            Payload.Contact("Jane", "Doe, Jr", "865 555 0100", " jane@example.com ", "Smoky; Co").Text);

    [Fact]
    public void Contact_leaves_out_empty_parts()
    {
        Assert.Equal("BEGIN:VCARD\r\nVERSION:3.0\r\nN:;Jane;;;\r\nFN:Jane\r\nEND:VCARD", Payload.Contact("Jane", "", "", "", "").Text);
        Assert.Null(Payload.Contact(" ", "", "1", "", "").Text);
        Assert.Equal("Smoky Co", Payload.Contact("", "", "", "", "Smoky Co").Name);
    }

    [Fact]
    public void Email_marks_special_characters() =>
        Assert.Equal("mailto:me%2Bqr@example.com?subject=Q%26A%20%C3%BC&body=one%0D%0Atwo", Payload.Email("me+qr@example.com", "Q&A ü", "one\ntwo").Text);

    [Theory]
    [InlineData("")]
    [InlineData("name")]
    [InlineData("@example.com")]
    [InlineData("name@")]
    [InlineData("a b@example.com")]
    public void Email_needs_an_address(string to) => Assert.Null(Payload.Email(to, "", "").Text);

    [Theory]
    [InlineData("+1 (865) 555-0100", "TEL:+18655550100")]
    [InlineData("865.555.0100", "TEL:8655550100")]
    [InlineData("*21#", "TEL:*21#")]
    [InlineData("call me", null)]
    [InlineData("--", null)]
    public void Phone_keeps_what_can_be_dialled(string number, string? expected) => Assert.Equal(expected, Payload.Phone(number).Text);

    [Fact]
    public void Message_holds_number_and_text() => Assert.Equal("SMSTO:+18655550100:Hi: there", Payload.Message("+1 865 555 0100", "Hi: there").Text);

    [Fact]
    public void Event_with_times() =>
        Assert.Equal("BEGIN:VEVENT\r\nSUMMARY:Party\r\nDTSTART:20261231T183000\r\nDTEND:20270101T010000\r\nLOCATION:Main St 1\\, Gatlinburg\r\nDESCRIPTION:Bring\\nsnacks\r\nEND:VEVENT",
            Event(startTime: "6:30 PM", endDate: "1/1/2027", endTime: "1:00 AM", place: "Main St 1, Gatlinburg", notes: "Bring\r\nsnacks").Text);

    [Fact]
    public void Event_without_times_takes_whole_days()
    {
        Assert.Contains("DTSTART;VALUE=DATE:20261231\r\nDTEND;VALUE=DATE:20270101\r\n", Event().Text);
        Assert.Contains("DTSTART;VALUE=DATE:20261231\r\nDTEND;VALUE=DATE:20270103\r\n", Event(endDate: "1/2/2027").Text);
    }

    [Fact]
    public void Event_dates_follow_the_users_country()
    {
        Assert.Contains("DTSTART:20270201T183000", Event(startDate: "01.02.2027", startTime: "18:30", culture: German).Text);
        Assert.Contains("DTSTART:20270102T183000", Event(startDate: "01/02/2027", startTime: "18:30").Text);
        Assert.Contains("DTSTART;VALUE=DATE:20270201", Event(startDate: "2027-02-01", culture: German).Text);
    }

    [Fact]
    public void Event_that_cannot_be_right_makes_no_code_and_says_why()
    {
        Assert.Equal("NeedEvent", Event(title: "").Missing?.Key);
        Assert.Equal("NeedStartDay", Event(startDate: "").Missing?.Key);
        Assert.Equal("Write the start day like 12/31/" + DateTime.Today.Year, Event(startDate: "soon").Missing?.ToString());
        Assert.Equal("BadStartTime", Event(startTime: "late").Missing?.Key);
        Assert.Equal("BadEndDay", Event(endDate: "later").Missing?.Key);
        Assert.Equal("BadEndTime", Event(startTime: "6:00 PM", endTime: "late").Missing?.Key);
        Assert.Equal("NeedStartTime", Event(endTime: "5:00 PM").Missing?.Key);
        Assert.Equal("EndsTooEarly", Event(endDate: "12/30/2026").Missing?.Key);
        Assert.Equal("EndsTooEarly", Event(startTime: "6:00 PM", endTime: "5:00 PM").Missing?.Key);
        Assert.Equal("NeedEndTime", Event(startTime: "6:00 PM", endDate: "1/1/2027").Missing?.Key);
    }

    [Theory]
    [InlineData("35.6532, -83.5070", "geo:35.6532,-83.507")]
    [InlineData("(35.6532,-83.5070)", "geo:35.6532,-83.507")]
    [InlineData("-90 180", "geo:-90,180")]
    [InlineData("91, 0", null)]
    [InlineData("0, 181", null)]
    [InlineData("35.6532", null)]
    [InlineData("north, west", null)]
    [InlineData("NaN, 0", null)]
    public void Location_reads_coordinates(string typed, string? expected) => Assert.Equal(expected, Payload.Location(typed).Text);

    [Fact]
    public void Location_uses_dots_in_every_country()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = German;
            Assert.Equal("geo:35.6532,-83.507", Payload.Location("35.6532, -83.5070").Text);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
