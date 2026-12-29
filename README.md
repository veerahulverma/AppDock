# AppDock

All your messaging, email and work apps in one Windows app: WhatsApp, Telegram, Gmail, Slack, X and 120+ more, each in its own tab.

**[Download AppDock.exe](https://github.com/veerahulverma/AppDock/releases/latest/download/AppDock.exe)** (about 69 MB, Windows 10 or 11). Nothing to install: it is one file, so just double-click it.

![AppDock with its gallery of apps: WhatsApp, Telegram, Discord, Slack and more](docs/add-an-app.png)

If Windows SmartScreen warns about an unknown publisher, it is because the file isn't code-signed. Click **More info → Run anyway**, or [build it yourself](#build).

## Features

- **Unlimited apps.** Pick from a gallery of 127 popular web apps or add any website. Add the same app more than once (for example, two WhatsApp accounts).
- **Separate logins.** Every app has its own storage, so accounts never mix.
- **Custom notifications per app.** Your own sound, popup color, duration and quiet hours for each app, plus Do not disturb and global quiet hours.
- **No account needed.** Nothing to sign up for, and no tracking.
- **Chrome extensions.** Add extensions you already have in Chrome or Edge, like Grammarly, to every app. Open an extension's own window from the puzzle-piece button in the header.
- **Dark and light mode.** Switches instantly from the header (Ctrl+Shift+T). Apps that have their own dark mode follow along.
- **PIN lock.** Locks when AppDock starts, after a set time away, or on Ctrl+L.
- **Sleeping apps.** Put apps you rarely use to sleep so they use no memory.
- **Clear cache.** Frees space without signing you out.
- Unread badges, a tray icon, start with Windows, backup and restore.

## Requirements

- Windows 10 or 11
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (already included in Windows 11)

## Build

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build -c Release
```

To make a single `AppDock.exe` that runs without .NET installed:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| Ctrl+1 … 9 | Switch to app 1–9 |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous app |
| F5 or Ctrl+R | Reload the app |
| Alt+Left / Alt+Right | Back / forward |
| Ctrl+N | Add an app |
| Ctrl+, | Settings |
| Ctrl+L | Lock |
| Ctrl+Shift+D | Do not disturb |
| Ctrl+Shift+T | Dark / light mode |

## Where your data is kept

Settings and logins are stored only on your PC, in `%APPDATA%\AppDock`. `settings.backup.json` holds the version before the last change; AppDock goes back to it if `settings.json` is damaged. App logos are downloaded from Google's public icon service.

## Author

Rahul Verma · [github.com/veerahulverma](https://github.com/veerahulverma) · [veehosty.com](https://veehosty.com)
