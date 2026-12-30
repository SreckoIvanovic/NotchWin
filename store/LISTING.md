# Microsoft Store listing (en-US)

Copy these into Partner Center → your app → Submission → Store listings → English (United States).

## Description

NotchWin brings a Dynamic Island–style notch to the top of your Windows screen. A small pill shows your battery, the time and the weather, or the cover of the song that is playing; rest the mouse on it and it smoothly grows into a panel with everything you reach for all day.

• Music – album art, title, seek bar, shuffle/repeat and playback controls for Spotify, browsers and any app that reports media to Windows, with an equalizer that moves with the sound
• Controls – switch Wi-Fi and Bluetooth, keep the PC awake, or turn on the battery saver
• File shelf – drop files on the notch and drag them out later, anywhere
• System – CPU, memory and how long the battery will last, with volume and brightness sliders
• Calendar – a big clock, today's date and every month
• Weather – your city, the next hours as a curve, UV index, wind and humidity, in °C or °F
• Notifications – banners drop out of the notch; click to open, swipe up to dismiss

It stays out of your way: the collapsed pill lets clicks through to the window beneath, it hides over fullscreen apps and Win + Alt + N hides or shows it at any time.

Free and open source, with no account, ads or tracking.

## What's new in this version

• A new look: pure black like a real notch, large covers that light it up in their color, clearer weather, system and calendar pages
• New Controls tab: Wi-Fi, Bluetooth, Keep awake and the battery saver
• The pill shows the cover and an equalizer while music plays, and Play opens the player you used last
• The System tab says how long the battery will last, a few seconds after you unplug
• New settings: turn banners or music in the pill off, and choose °C or °F
• Scroll over the icons to switch tabs, and over the calendar to see other months
• Opens more smoothly, and uses less processor time and memory
• Stays sharp and in place when you change the scaling or connect another display
• Fixed: old weather after sleep, the cover of the previous song, notifications with the wrong time, a song's position jumping back after you move it, and short freezes when opening a notification or changing the brightness

## Product features (one per line)

Music controls with album art for Spotify, browsers and other media apps
Song cover and equalizer in the closed notch
Switches for Wi-Fi, Bluetooth and the battery saver
Keep awake: the PC and its display stay on
Drag-and-drop file shelf
CPU and memory use, battery level and time left
Volume and brightness sliders
Calendar and clock
Hourly weather forecast in °C or °F
Notification banners from the notch
Smooth spring animations
Auto-hides over fullscreen apps
Win + Alt + N to hide or show

## Short description

A Dynamic Island–style notch for Windows with music, quick controls, files, system stats, weather and notifications.

## Search terms (max 7)

notch
dynamic island
widget
music controls
taskbar
desktop
productivity

## Other fields

- Category: Productivity (subcategory: none) · or Utilities & tools
- Privacy policy URL: https://github.com/SreckoIvanovic/NotchWin/blob/main/PRIVACY.md
- Website: https://github.com/SreckoIvanovic/NotchWin
- Support contact: https://github.com/SreckoIvanovic/NotchWin/issues
- Copyright: © 2026 Srecko Ivanovic
- Pricing: Free · Markets: all
- Age rating questionnaire: no violence, no user-generated content shared with others, no purchases → rated 3+ / Everyone

## Trailer and pictures

`store/Trailer` makes them from the app itself, with made-up songs, messages and files (see its README):

```powershell
dotnet run -c Release --project store/Trailer -- film store/out/trailer
dotnet run -c Release --project store/Trailer -- pictures store/out/trailer docs/screenshots
```

- Screenshots → Desktop: `screenshot-1-music.png` to `screenshot-8-notification.png`
- Trailers → `NotchWin-trailer.mp4`, title "NotchWin: a notch for Windows", thumbnail `trailer-thumbnail.png`
- Store logos and images → 16:9 super hero art: `super-hero-art.png`. The trailer is at the top of the page only if this one is there.

## Notes for certification (Submission options → Notes for certification)

NotchWin is a full-trust desktop app (WPF, .NET). Restricted capabilities:

- runFullTrust: the app is a Win32 desktop app.

Other capabilities: userNotificationListener (shows the user's Windows notifications in the notch, after the user allows it), location (approximate location for the weather forecast, rounded to ~1 km; Windows also asks for it before it lists the Wi-Fi networks in range), radios (switches Wi-Fi and Bluetooth when the user clicks them in the Controls tab), wiFiControl and bluetooth (the lists behind the arrows on those two: networks in range and paired devices, to connect to one with a click), internetClient (weather data from Open-Meteo). Networks and devices are only shown, never saved or sent.

How to test: after launch a black pill appears at the top center of the main display. Rest the mouse on it to open the panel; click the icons in the top bar to switch tabs. Right-click the open panel for settings. Win + Alt + N hides/shows it. The four switches are in the second tab, and the arrows on the first two open the networks and the devices. The timer is in the calendar tab. The battery saver can only be switched on a laptop that runs on battery; its tile says so otherwise.
