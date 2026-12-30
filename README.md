# QR Code Maker

Makes and reads QR codes for links, Wi-Fi, contacts and more, with your own colors and logo. For Windows.

![Making a code for a link](docs/screenshot.png)

## What it does

- Makes codes for text and links, Wi-Fi, contacts, email, phone calls, text messages, events and places. You fill in the boxes, and the code changes while you type
- Three file types:
  - **PNG** is for screens and sharing
  - **SVG** is for print, and stays sharp at any size
  - **JPG** is for sites that don't take PNG
- Choose the folder once and everything is saved there. A file that is already there is never replaced. **Save as** lets you pick the name and place yourself
- Your own colors and a logo in the middle. It warns you when phones may not be able to read the colors
- Reads codes too: open, paste or drop a picture
- Works without the internet. It only goes online when you check for updates
- Light and dark mode

## How to use it

1. Pick what the code is for at the top, and fill in the boxes.
2. Pick a file type on the left.
3. Press **Save**, or **Copy** to paste it somewhere else.

To read a code, press **Read a QR code**, or press Ctrl+V after copying a picture of one.

One code holds up to 2,953 plain letters, or 2,331 with a logo. Accents, emoji and other alphabets take more room. Shorter text makes a code that is easier to scan.

A Wi-Fi code holds the password in plain text, so anyone who can scan it can read it.

## Installing and removing it

Run `QRCodeMaker-Setup-2.0.0.exe`. It installs for you alone, so it doesn't ask for administrator rights. To remove it, open Settings > Apps > Installed apps, or the Control Panel. Your saved codes stay.

It needs 64-bit Windows 10 or 11. Nothing else has to be installed.

## Building it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or a newer one.

```
dotnet build
dotnet test tests
```

`powershell -ExecutionPolicy Bypass -File installer\build.ps1` makes the installer. That also needs [NSIS](https://nsis.sourceforge.io). Add `-Certificate` and the thumbprint of a code-signing certificate to sign it.

## Built with

[QRCoder](https://github.com/codebude/QRCoder) and [ZXing.Net](https://github.com/micjahn/ZXing.Net).

## License

[MIT](LICENSE)
