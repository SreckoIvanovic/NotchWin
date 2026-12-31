# Trailer and pictures

This program makes the trailer, the screenshots for the Store and the pictures in the README. It draws the real notch
(`NotchView`) picture by picture and fills it with songs, messages, files, networks and weather that don't exist. The result looks
exactly like the app, every run gives the same film, and nothing private can get into it.

```powershell
dotnet run -c Release --project store/Trailer -- film store/out/trailer
dotnet run -c Release --project store/Trailer -- pictures store/out/trailer docs/screenshots
```

The film takes about two minutes. Everything it needs comes with Windows and .NET, there is nothing else to install.

| File | What for |
|---|---|
| `NotchWin-trailer.mp4` | Partner Center: 1920 × 1080, 60 pictures per second, H.264 and AAC |
| `trailer-thumbnail.png` | Partner Center: the picture before the trailer plays |
| `super-hero-art.png` | Partner Center: 16:9 super hero art. The Store shows trailers at the top of the page only if there is one |
| `screenshot-*.png` | Partner Center: screenshots |
| `NotchWin-trailer-small.mp4` | GitHub, chats: 1280 × 720, small enough for the 10 MB that GitHub takes. `docs/trailer.mp4` is a copy of it |
| `soundtrack.wav` | The sound on its own |

The animation at the top of the README is a second, shorter film without words. `docs/notchwin-wide.webp` is the same in 16:9, for
my GitHub profile. `make_loop.py` says how to make both.

## Changing it

- `Story.cs` is the script: what happens on which beat of the music, and the words.
- `Demo.cs` has the songs, messages, files, networks, devices and the weather.
- `Scene.cs` has the camera, the pointer and the words on the screen; `Windows.cs` everything else on the desktop and
  `Landscape.cs` the wallpaper and the photos.
- `Soundtrack.cs` makes the music and the sounds from what happens in the story. When something moves to another beat, its
  sound moves along.
- `Movie.cs` writes the MP4 file with the encoders that are part of Windows.

`look <folder> <seconds ...>` draws single pictures of the film in a few seconds, and `check <folder>` draws every state of
the notch, which is handy after changing how the app looks.
