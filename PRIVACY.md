# NotchWin privacy policy

*Last updated: December 30, 2026*

NotchWin is a desktop app that runs entirely on your computer. It has no account, no ads, no analytics and no telemetry,
and the developer does not collect or receive any of your data.

## What stays on your computer

NotchWin reads the following to show it in the notch. None of it is stored elsewhere or sent anywhere:

- **Notifications.** Windows notifications are read with your permission (Windows asks the first time).
  To open a clicked notification, NotchWin reads a temporary local copy of the Windows notification database and deletes it right after.
- **Media.** The title, artist, album art and playback state that apps report to Windows. While something plays, NotchWin also asks
  Windows how loud the sound is, to move the equalizer. It never listens to or records the sound itself.
- **System information.** CPU and memory usage, battery level, volume and display brightness.
- **Wi-Fi and Bluetooth.** Whether they are on, and the names of the network and of the devices they are connected to. While you have one of
  the lists open, also the networks in range, or your paired devices and how full their batteries are. When you connect headphones, NotchWin
  shows their name and how full they are. It switches and connects only when you click.
- **Files you drop on the notch.** Only their names, paths and small previews are kept, and only while the app is running.

Your settings (`settings.json`), which include the name or the location of the media player you used last, and a small diagnostic log (`log.txt`) are saved on your computer, in `%APPDATA%\NotchWin` (or, for the Microsoft Store version, in the app's own folder under `%LOCALAPPDATA%\Packages`).
They are never uploaded. Networks and devices are in neither of them.

## What is sent over the internet

The only network requests NotchWin makes are for the weather:

- **Your approximate location.** If you allow location access in Windows, NotchWin rounds the coordinates to about 1 km and sends them to
  [Open-Meteo](https://open-meteo.com/en/terms) (weather forecast) and [OpenStreetMap Nominatim](https://osmfoundation.org/wiki/Privacy_Policy)
  (the name of your city).
- **Your city.** If you set a city in the settings instead, its name is sent to Open-Meteo's geocoding service.

These services receive the request like any website does (including your IP address) under their own privacy policies.
If you don't allow location access and set no city, NotchWin makes no network requests.

Windows shows the Wi-Fi networks in range only to apps that may use your location, because they tell where a PC is. NotchWin puts them in
the list and sends them nowhere. Without the permission that list stays empty.

## Your choices

- Turn off notification or location access at any time in **Windows Settings → Privacy & security**.
- Uninstalling NotchWin removes the app. The Microsoft Store version also removes its settings and log; for the other versions, delete `%APPDATA%\NotchWin`.

## Contact

Questions or concerns: open an issue at <https://github.com/SreckoIvanovic/NotchWin/issues>.
