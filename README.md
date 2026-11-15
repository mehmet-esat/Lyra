<div align="center">

<img src="docs/icon.png" width="128" alt="Lyra icon">

# Lyra

**A music island for Windows.** The song you're playing sits at the top of your screen, lyrics turn into constellations, and your screen edges glow with the beat.

Inspired by the Mac app [Needle](https://needlemac.com); code, name and artwork are written from scratch.

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![WPF](https://img.shields.io/badge/UI-WPF-6C3FC5)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

**English** · [Türkçe](README.tr.md)

<img src="docs/stars.webp" width="820" alt="Full-screen lyrics in the Stars style: each sung word becomes a star of a constellation">

</div>

---

## What it does

Lyra listens to Windows' own media system, so it works out of the box with **Spotify, Apple Music, YouTube in your browser (Chrome, Edge, Firefox) and Windows Media Player**.

### 🏝️ The island
A small black pill at the top centre of your screen.
- **Idle:** clock and weather
- **Playing:** spinning album cover and bars that move with the music
- **Hover:** song title and artist
- **Click:** cover, progress bar, previous / play / next, the current lyric line and a 6-hour forecast
- Pops open for a few seconds when a new song starts
- Two shapes: **Floating** (like an iPhone) and **Classic** (attached to the screen edge)

### ✨ Full-screen lyrics
Lyrics synced to the song (from [LRCLIB](https://lrclib.net)). Styles:
- **Lines:** the current line grows, the rest fade back
- **Big words:** the line appears word by word
- **Stars (constellation):** every sung word lights up the next star of a constellation and the lines are drawn as you go. Real constellations (Orion, the Big Dipper, Scorpius, the Summer Triangle…) mix with invented ones that look just as random as the real sky (*Salamandra*, *Lanterna*, *Vultur*…). The name appears halfway through.
- **Stars (random):** every word drops next to the previous one, wandering across the screen

Backgrounds:
- **White frame:** the album's colour behind a glowing white frame around the screen, with a light running along it
- **Cover:** a blurred album cover
- **Black**

A big clock sits on top; controls and volume at the bottom hide when the mouse stops. The volume slider changes the playing app's own volume (Spotify, Chrome…), not your whole PC. The screen won't go to sleep while lyrics are open.

### 🌈 Beat glow
While music plays, the edges of your screen glow with the beat. Colours come from the album cover and slowly flow around the screen.

### 💿 Desktop record
A spinning turntable, or an aura glowing around the cover, sitting on your desktop. Drag it anywhere; double-click to play or pause.

### 🖥️ Multi-monitor and game-friendly
- The island and beat glow run separately on every monitor, including mixed scaling (e.g. 4K + 1440p).
- Windows open on the monitor of the island you clicked.
- If a game or full-screen video is running on a monitor, the island and glow switch off there by themselves.

## Install

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/mehmet-esat/Lyra.git
cd Lyra/Lyra
dotnet build -c Release
```

The app: `Lyra\bin\Release\net10.0-windows10.0.19041.0\Lyra.exe`

Once it's running, the Lyra icon appears in the bottom-right corner next to the clock. Click it for settings, right-click for a quick menu. You can turn on "start with Windows" in settings.

## Keyboard (lyrics screen)

| Key | Action |
|---|---|
| `Space` | Play / pause |
| `←` `→` | Previous / next song |
| `↑` `↓` | Volume |
| `Esc` | Close |

## Privacy

No account, no tracking, no ads. The only data that leaves your PC:
- **Song title and artist** → [LRCLIB](https://lrclib.net) (for lyrics)
- **The city you type in settings** → [Open-Meteo](https://open-meteo.com) (for weather)

Settings live in `%AppData%\Lyra\settings.json`, only on this PC.

## Under the hood

- C# / WPF, .NET 10
- Now playing: Windows `GlobalSystemMediaTransportControls`
- Beat: WASAPI loopback of your speaker output ([NAudio](https://github.com/naudio/NAudio))
- Volume: the playing app's session in the Windows volume mixer
- Constellations: approximate sky coordinates (J2000) and traditional stick figures; invented ones are generated from fixed seeds, so each always has the same shape

## Thanks

- Idea: [Needle](https://needlemac.com). Lyra is an independent project and not affiliated with Needle.
- Lyrics: [LRCLIB](https://lrclib.net)
- Weather: [Open-Meteo](https://open-meteo.com) (CC BY 4.0)
- Audio: [NAudio](https://github.com/naudio/NAudio) (MIT)

## Why "Lyra"?

Lyra is a constellation named after an ancient stringed instrument. Music and stars: the two halves of the app.

## License

[MIT](LICENSE)
