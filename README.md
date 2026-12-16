<p align="center">
  <img src="Assets/logo.gif" width="128" alt="golenotch logo">
</p>

<h1 align="center">golenotch</h1>

<p align="center">
  An animated notch for the top of your Windows screen.<br>
  <a href="https://github.com/Manish-Tamang/golesnotch/releases/latest"><b>Download</b></a> ·
  <a href="CHANGELOG.md">Changelog</a>
</p>

<p align="center">
  <a href="https://github.com/Manish-Tamang/golesnotch/actions/workflows/build.yml"><img src="https://github.com/Manish-Tamang/golesnotch/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <a href="https://github.com/Manish-Tamang/golesnotch/releases/latest"><img src="https://img.shields.io/github/v/release/Manish-Tamang/golesnotch" alt="Latest release"></a>
</p>

Closed, it's a small pill with the clock and battery. Hover it and it opens into music controls, lyrics, your notifications and more. Native C# and WPF, about 64 MB of memory.

## Features

- **Music**: cover, controls, seek bar and synced lyrics, for Spotify, browsers and most players
- **File shelf**: drop files on the notch, drag them out later
- **Notifications**: pop up in the notch, with a page of recent ones
- **Focus timer**, shown in the closed pill while it runs
- **Popups** for the charger, battery, volume, brightness and connected devices
- **Wi-Fi and Bluetooth** switches, and Bluetooth pairing, from the notch
- **Tray page** for desktops without a taskbar, such as Seelen UI
- **Floating or classic** style, and it sleeps into a thin strip when idle

## Use

Hover the notch to open it and move away to close it. Switch pages with the side arrows, the page dots, the mouse wheel or a two-finger swipe. Right-click it for **Settings** and **Quit**.

Windows SmartScreen may warn you the first time, because the exe isn't signed: click **More info → Run anyway**.

## Build

Needs Windows 10 (2004 or later) or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run
```

To make an exe, run `dotnet publish -c Release -r win-x64 -o publish`. Pushing a `v*` tag builds both release zips on GitHub Actions.

## Privacy

No telemetry and no account. Lyrics are looked up on [LRCLIB](https://lrclib.net), which receives the song's title and artist. Notifications and shelf files stay on your PC.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how it works.

## License

[MIT](LICENSE)
