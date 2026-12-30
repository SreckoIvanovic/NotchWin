<p align="center">
  <img src="Assets/NotchWin.png" width="96" alt="NotchWin icon">
</p>

<h1 align="center">NotchWin</h1>

<p align="center">
  A Dynamic Island–style notch for Windows 10/11: music, quick controls, a file shelf, system stats,
  calendar, weather and notifications — always one hover away at the top of your screen.
</p>

<p align="center">
  <a href="https://github.com/SreckoIvanovic/NotchWin/actions/workflows/ci.yml"><img src="https://github.com/SreckoIvanovic/NotchWin/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI status"></a>
</p>

<p align="center">
  <img src="docs/notchwin.webp" alt="The notch opens under the mouse, skips a song, keeps the PC awake, shows the system, the weather and the calendar, and closes again" width="830">
</p>

<p align="center">
  <a href="docs/trailer.mp4?raw=true">Trailer with sound</a> (53 seconds, 7.3 MB)
</p>

---

## Features

- **Live pill** – battery level (fills in proportion, green with a bolt while the charger is plugged in, yellow while Windows saves it), clock and the current outdoor weather.
  While music plays, its cover and an equalizer that moves with the sound replace battery and weather.
- **Smooth, spring-based animations** – the notch grows and shrinks like a real island; interrupting it mid-way stays fluid.
- **Music** – title, artist, album art, seek bar, shuffle/repeat and playback controls for Spotify, browsers and any app that reports media to Windows. The notch glows in the color of the cover.
  When nothing is playing, Play opens the player you used last.
- **Controls** – Wi‑Fi and Bluetooth, with the network and the devices they are connected to, **Keep awake** (neither the PC nor its display goes
  to sleep until you turn it off or close NotchWin) and, while the laptop runs on battery, the battery saver.
- **File shelf** – drop files on the notch, then drag them out anywhere later, one by one or all at once.
- **System** – CPU with a graph of the last minute, memory (GB used), battery (time left) and volume and brightness sliders (drag, click or scroll; brightness works on laptop displays).
- **Calendar** – big clock, today's date and the month, with the months before and after it a scroll away.
- **Weather** – your city, the next hours as a curve, UV index, wind and humidity, in °C or °F.
- **Notifications** – banners drop out of the notch; click one to open what it points to (e.g. the screenshot you just took),
  swipe it up to put it away (it stays in the list) or hit its ✕ to delete it. Clear one or all from the Notifications tab.
- **Stays out of your way** – the collapsed pill lets clicks through to the window beneath, hides over maximized and fullscreen windows (rest the mouse at the top edge to reveal it), and `Win + Alt + N` hides/shows it anytime.
- **Starts with Windows** and installs like a regular app (Start menu entry, uninstall from Settings).

## Screenshots

| Music | Controls |
|:---:|:---:|
| ![Music tab](docs/screenshots/music.png) | ![Controls tab](docs/screenshots/controls.png) |
| **System** | **Weather** |
| ![System tab](docs/screenshots/system.png) | ![Weather tab](docs/screenshots/weather.png) |
| **Calendar** | **File shelf** |
| ![Calendar tab](docs/screenshots/calendar.png) | ![File shelf](docs/screenshots/files.png) |
| **Notifications** | **Notification banner** |
| ![Notifications tab](docs/screenshots/notifications.png) | ![Notification banner](docs/screenshots/notification.png) |
| **Closed** | **Closed, while music plays** |
| ![The closed notch: battery, clock and weather](docs/screenshots/pill.png) | ![The closed notch while music plays: cover, clock and equalizer](docs/screenshots/pill-music.png) |

## Download

**[Get NotchWin from the Microsoft Store](https://apps.microsoft.com/detail/9P9Q5R62G2FV)**: the easiest way. It installs and updates automatically, with no SmartScreen warning.

Or download the standalone version:

**[⬇ Download the latest NotchWin.zip](https://github.com/SreckoIvanovic/NotchWin/releases/latest)** (76 MB): Windows 10 (19041+) or Windows 11, x64.

In it is a single self-contained file, .NET included, with nothing else to install. Unpack it, run it and the notch appears at the top of your screen. `NotchWin.exe` in the same place is that file as it is (200 MB).
Windows SmartScreen may warn that the publisher is unknown, because the app is not code-signed: click **More info → Run anyway**.

Or install it with [Scoop](https://scoop.sh):

```powershell
scoop bucket add sreckoivanovic https://github.com/SreckoIvanovic/scoop-bucket
scoop install notchwin
```

## Build from source

Requirements: Windows 10 (19041+) or Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/SreckoIvanovic/NotchWin.git
cd NotchWin
.\Install.cmd
```

`Install.cmd` builds a single self-contained `NotchWin.exe`, installs it to `%LOCALAPPDATA%\Programs\NotchWin`
(no admin rights needed), adds a Start menu shortcut and an entry in **Settings → Apps → Installed apps**, and starts it.
Run it again to update. To uninstall, use **Settings → Apps → Installed apps → NotchWin → Uninstall**.

To just run it from source:

```powershell
dotnet run -c Release
```

To run the tests:

```powershell
dotnet test tests/NotchWin.Tests
```

## Usage

| Action | How |
|---|---|
| Open the notch | Rest the mouse on the pill for a moment |
| Switch tabs | Click the icons in the top bar, or scroll over it |
| Keep a file | Drag it onto the notch; drag it out again to copy it anywhere |
| Switch Wi‑Fi, Bluetooth, Keep awake or the battery saver | Click its tile in the Controls tab |
| Change volume or brightness | Drag, click or scroll the sliders in the System tab |
| Open a notification | Click the banner or the item in the Notifications tab |
| Put a banner away | Drag it up (it stays in the Notifications tab) |
| Delete a banner's notification | Hover the banner and click its ✕ |
| Reveal over a maximized window | Rest the mouse at the very top edge of the screen |
| Hide / show | `Win + Alt + N` |
| Settings | Right-click the open notch |

**Tip:** to see notifications only in the notch (no Windows banners), turn on
*Settings → System → Notifications → Do not disturb* — notifications still reach the notification center, where NotchWin reads them.

## Settings

Right-click the open notch and choose **Settings…**:

- **Start with Windows** – on by default.
- **Hide over maximized and fullscreen windows** – on by default.
- **Show new notifications** – turns the banners off or on. The Notifications tab keeps working without them.
- **Show what is playing in the closed notch** – the cover and the equalizer in the pill.
- **Weather city** and **°C or °F** – leave the city empty to use your Windows location.

The first two are also in the right-click menu itself.

The settings are stored in `%APPDATA%\NotchWin\settings.json`. If you edit the file by hand, restart NotchWin afterwards. If it has
a typo, NotchWin uses the defaults and keeps your version as `settings.invalid.json` next to it.

## How it works

- **WPF on .NET 10** with WinRT APIs: `GlobalSystemMediaTransportControlsSessionManager` (media),
  `UserNotificationListener` (notifications), `Geolocator` (location), `Radio` (Wi‑Fi and Bluetooth).
- **NAudio** for the system volume and for the loudness that moves the equalizer, **WMI** (`WmiMonitorBrightness`) for
  display brightness.
- Keep awake is `SetThreadExecutionState`, the same request that video players make while a film is running.
- Windows has no switch for the battery saver that an app may use, only the battery level at which it comes on by itself.
  Windows reads that level when a power plan is activated, so NotchWin activates the current plan with another level and
  puts yours back right away. When you plug the PC in or close NotchWin, your own level counts again. It works on battery
  only: Windows doesn't go by that level while the PC is plugged in.
- Everything moves on damped springs, so a movement can change its mind halfway. With *Animation effects* turned off in
  Windows, it goes straight to the end.
- Weather from **[Open-Meteo](https://open-meteo.com)**, city name from **OpenStreetMap Nominatim**; coordinates are rounded
  to about 1 km before they are sent.
- Opening a clicked notification reads the toast's launch action from a copy of the Windows notification database
  (Windows' built-in SQLite) and activates it the same way Windows does.
- Start with Windows uses a per-user Task Scheduler sign-in task plus the classic `Run` entry as a fallback.

### CPU use at rest

With the notch collapsed, nothing playing and the laptop plugged in, NotchWin uses about 0.7 % of one CPU core, down from
3.4 % in version 1.0.2:

| | 1.0.2 | 1.1.0 |
|---|---|---|
| CPU time per second | 34 ms | 7 ms |
| CPU cycles per second | 80 million | 19 million |
| Private memory | 163 MB | 125 MB |

Most of it is the price of waking up, so everything that has to be checked again and again shares one timer. It is quick
(every 30 ms) only while the mouse moves near the pill, and once the mouse has been still for two seconds it slows down to four
times a second. Averages of three copies of each version, built like the `NotchWin.exe` that people download, running side by
side twice for 40 seconds after warming up (Intel Core i5-1335U).

Since version 1.3.0 `NotchWin.exe` isn't compressed any more. It takes 200 MB on the disk instead of 82 MB, but the notch is
there after 0.8 seconds instead of 1.0, and the private memory went from 128 MB down to 61 MB: a compressed program is unpacked
into memory at every start.

## Project structure

```
NotchWin/
├── MainWindow.xaml(.cs)        the window: where the notch is, when it opens, closes and hides
├── SettingsWindow.xaml(.cs)    settings window
├── Views/                      the notch itself, one view per tab, and the banner
├── Controls/                   equalizer, sliders, curves, shadow and other things that draw themselves
├── Theme.xaml                  colors, text and button styles
├── Spring.cs, Motion.cs        damped springs, and what steps them frame by frame
├── NotchShape.cs               the outline of the notch
├── CoverColor.cs, Beat.cs      the color of a cover, and sound turned into bars
├── HoverGate.cs, HoverPolling.cs  when the mouse means it, and how often to look
├── Rounds.cs                   one timer for everything that is checked again and again
├── WeatherIcons.cs, Formatting.cs  vector weather icons; temperatures, times and months as text
├── Services/
│   ├── MediaService.cs         now playing + controls
│   ├── AudioService.cs         system volume and loudness
│   ├── BrightnessService.cs    display brightness
│   ├── RadioService.cs         Wi-Fi and Bluetooth
│   ├── KeepAwake.cs, BatterySaver.cs  the other two switches
│   ├── Apps.cs                 finds and opens other programs, like the player used last
│   ├── SystemStats.cs          CPU, memory, battery
│   ├── NotificationService.cs  reads Windows notifications
│   ├── NotificationActivator.cs opens a clicked notification
│   ├── WeatherService.cs       weather + forecast
│   └── Settings.cs             settings, start with Windows, log
├── tests/NotchWin.Tests/       unit tests (xUnit)
├── store/                      Microsoft Store package and listing
│   └── Trailer/                draws the trailer and the pictures on this page
├── installer/                  Install.ps1 / Uninstall.ps1
└── Install.cmd                 one-click install / update
```

## License

[MIT](LICENSE) © 2026 Srecko Ivanovic
