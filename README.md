# Music Mini

A small Windows desktop player for YouTube Music. It shows the full site in its own window, turns into a mini player when you shrink that window, and puts playback controls on the taskbar.

Unofficial project. Not affiliated with, or endorsed by, YouTube or Google.

![A small browser app window still shows a web page, while the same window in Music Mini shows the cover, title, progress bar and playback buttons](docs/shrink.png)

![A button in the player bar turns the full window into a mini player in the bottom-right corner of the screen, right above the taskbar](docs/corner.png)

![With Music Mini minimized, the cover and playback buttons appear on the taskbar next to the clock](docs/taskbar.png)

![A taller mini player with a large cover, and the taskbar preview with cover, title and playback buttons](docs/more.png)

*The images show the Music Mini interface with a made-up song. The full window, desktop, taskbars and browser app are simplified drawings.*

## Compared with the browser app

This compares Music Mini with YouTube Music installed as an app from Chrome.

| | Browser app | Music Mini |
|---|---|---|
| Small window | Same web page, squeezed | Mini player |
| Controls on the taskbar | No, use the Windows media controls | Yes, while minimized |
| Taskbar icon | YouTube Music logo | Current cover |
| Always on top | No | Yes, in the mini player |
| Title bar | Yes | None, the window buttons are part of the app |
| Signing in | Uses your existing browser session | Separate, and Google may refuse it |
| Memory | Shares processes with an open browser | Similar to a separate browser tab |

If you always have Chrome open and do not need the mini player or taskbar controls, the browser app is the lighter choice.

## Download

1. Get `MusicMini.exe` from the [latest release](../../releases/latest).
2. Double-click it. There is nothing to install.

The exe is not code-signed, so Windows SmartScreen may warn you the first time. Choose **More info**, then **Run anyway**, or [build it yourself](#build-from-source).

**Requirements:** 64-bit Windows 10 or 11, .NET Framework 4.8, and the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Windows 11 includes both.

## Features

- **Full view:** the regular YouTube Music site, with search, playlists and lyrics. The sidebar hides when the window is narrow. There is no title bar: the window buttons sit at the end of the top row.
- **Mini player:** make the window smaller than 500 px wide or 380 px high to get the cover, title, progress bar and controls. Click the cover to play or pause. The window buttons appear only while you point at the player.
- **Dock to the corner:** while a song is loaded, the button at the right end of the player bar turns the window into a mini player in the bottom-right corner, right above the taskbar.
- **Taskbar controls:** while the window is minimized and music is playing, the cover and the previous, play/pause and next buttons sit next to the system tray. They stay for 30 seconds after you pause.
- **Taskbar icon:** shows the current cover. Hover over it for a preview with playback buttons.
- **Always on top:** use the pin button in the mini player.

| Action | How |
|---|---|
| Switch between full view and mini player | `Ctrl+M` |
| Go back to the full view | Point at the mini player and click its middle window button |
| Move the window | Drag an empty part of the top row or of the mini player |
| Open the window from the taskbar controls | Click the cover |
| Hide the taskbar controls until the next start | Right-click them |

## Good to know

- **Signing in is optional.** Search and playback work without an account. Google may refuse to sign you in inside an embedded browser, and this app does not try to work around that.
- **Memory use is similar to a browser tab.** The app is under 1 MB, but YouTube Music runs on WebView2, which is based on Chromium. In one test it used about 650 MB in full view and 500 MB in the mini player.
- **Ads still play** unless your account has YouTube Premium.
- The app's own buttons and messages are in Indonesian.
- The taskbar controls appear on the primary monitor only, and can cover app icons when the taskbar is full.

## Privacy

Music Mini has no analytics and no server of its own. Its script runs only on `music.youtube.com`, where it reads the current song and playback position and presses the player buttons. It does not read what you type on Google's sign-in page.

Cookies and settings are stored in `%LOCALAPPDATA%\MusicMini`. If you sign in, that folder contains your session, so do not share it. Delete it to reset the app.

## Build from source

You need the [.NET SDK](https://dotnet.microsoft.com/download) on Windows.

```
dotnet build -c Release
```

The result is `bin\Release\net48\MusicMini.exe`. The other files in that folder are not needed.

| File | Purpose |
|---|---|
| `MainWindow.xaml`, `MainWindow.xaml.cs` | Window, mini player and WebView2 setup |
| `TaskbarPanel.cs` | Controls next to the system tray |
| `bridge.js` | Script that connects the page to the app |
| `Native.cs` | Taskbar preview |
| `Bundle.cs` | Loads WebView2 from inside the exe |

Third-party licenses are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
