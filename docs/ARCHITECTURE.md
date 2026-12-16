# Architecture

This explains how Notch is put together, why a few things are done the way they are, and how to add to it.

## The window

`Views/NotchWindow` is one borderless, transparent, always-on-top window, 760 × 400 pixels, centred at the top of the primary monitor. It never moves or resizes.

Windows treats fully transparent pixels of such a window as not there: clicks on them go to whatever is behind. So the only "solid" part is the black island drawn inside it.

`Interop/Native.MakeOverlay` adds two window styles: one that keeps it out of the taskbar and Alt+Tab, and one that stops it taking keyboard focus when clicked. That second style is why the notch has buttons but no text boxes: it can't receive typing.

**Staying on top.** The window is always-on-top, but another always-on-top window used after it would still cover it. `Native.WatchForeground` reports every time a different window comes forward, and the notch then puts itself back in front (`Native.BringToTop`). The same moment is used to check for a fullscreen app. Windows' own overlays (Alt+Tab, Start, Task View) cover the whole screen while open, and so do the task switchers and launchers of replacement desktop shells such as Seelen UI. `Native.IsFullscreenAppOnPrimary` recognises them by window class and process name (`ShellProcesses`) so the notch doesn't hide for them, and a fullscreen window has to stay in front for over a second before the notch hides at all. They are drawn in a system layer no ordinary app can draw above.

**Sideways scrolling.** WPF has no event for horizontal scrolling, so `NotchWindow.OnWindowMessage` listens for the raw `WM_MOUSEHWHEEL` message that a two-finger sideways swipe produces. `OnScroll` turns one swipe into one page change by ignoring the rest of the swipe's momentum.

## The island and why it animates smoothly

The black island is `Controls/IslandShape`, which draws a single rounded rectangle, its `Outline`. Opening, closing and resizing the notch means changing that rectangle's size and corner radius. The same geometry is used as the clip for the content, so content can never spill outside the black.

Two things make it feel smooth.

**Nothing is laid out again while it moves.** The obvious way to resize something in WPF is to animate its `Width` and `Height`. That re-runs layout for everything inside it on every frame, and the animation stutters. Changing a geometry only touches the renderer.

**It moves on a spring, not a timed curve.** The island's width, height and radius are each a `Core/Spring`: a small physics simulation stepped once per frame. A spring has a velocity and keeps it when the target changes. A timed animation that is interrupted has to start again from a standstill, which shows as a hitch when you sweep the mouse in and out. `IslandShape.MoveTo` just gives the springs a new target. Growing uses a slightly bouncy spring; shrinking uses one that settles without overshoot.

The same idea applies to content:

- Every view and page is laid out once, at its own size, and is not resized while the island moves. Where a real layout change is needed (the music player narrows when lyrics open beside it), it happens in one step while that panel is faded out.
- Things that move (pages sliding, the page dots following the bottom edge, lyrics scrolling) use render transforms, not layout.
- WPF draws in software unless the "Draw with the graphics card" setting is on (`AppSettings.GpuRendering`, read once at start-up in `App.OnStartup`). The window is transparent, so WPF reads every GPU-drawn frame back into memory anyway, and loading the graphics driver for that cost about 240 MB of private memory on an Intel laptop (about 300 MB against 64 MB) for no measurable CPU saving.

The rectangle's top edge rides on a spring too, and `IslandShape.MoveTo` takes an `IslandEdge` that says where it should be. In classic style the rectangle starts above the top of the screen, so its top corners are cut off, and two small shoulder shapes follow its sides to curve it into the screen edge. The top edge shares the radius's spring settings exactly, so it stays locked to the radius and the cut-off corners never show. While asleep (`Tucked`) the top edge goes above the screen in either style and the island becomes a thin strip against the top edge. In floating style the island's gap is dropped while it sleeps (its springs are shifted by the same amount, so nothing jumps), because a strip drawn above the island's own area didn't show. The shoulders fade in and out instead of appearing at once.

The album glow is a gradient drawn over the same outline, so it follows the island for free.

## Modes

The notch is always in one of four modes (`NotchWindow.Mode`):

| Mode | Shows | Size |
| --- | --- | --- |
| Sleeping | Nothing: a thin strip against the top edge | 96 × 6 |
| Collapsed | The pill: battery ring or cover, clock, equalizer bars; or the current lyric line | Width from settings (340 with a lyric line) × 32 |
| Hud | A short popup: a status banner, the volume bar or a notification card | 380 × the content's height |
| Expanded | One of the pages, plus the page dots or page icons | The page's width × its height |

`SetMode` does three things: `ApplyIsland` sends the island towards the new mode's size, `ApplyViews` cross-fades the stacked views so only the right one is visible, and between Collapsed and Expanded `StartMorph` flies the shared elements across (below). Views blur slightly as they fade out and come into focus as they fade in; the blur is removed once a view is fully in, so its text is crisp.

**Sleep.** After `SleepAfterSeconds` with the pill untouched, the notch goes to Sleeping, so it covers almost nothing at the top of the screen. Pointing at the strip opens it (or wakes it to the pill when the notch opens on click). A popup that arrives while it's asleep wakes it and puts it back to sleep afterwards.

**Where the pointer is.** The strip is only a few pixels tall, and in floating style there's a transparent gap between the screen edge and the island where WPF sees no mouse at all. So opening, closing and sleeping check the real pointer through `IsCursorOverIsland`, which asks Windows and counts the gap above the island as part of it. WPF also loses track of the mouse during drag and drop, which is why the drag code uses it too.

**The morph.** When the notch opens on a page that shows something the pill was showing (the clock, the album cover, the timer's countdown and ring), that element flies from the pill to its place on the page, growing as it goes, and back when the notch closes. A page names its matching elements through `NotchPage.MorphTarget`, using the keys in `MorphKeys`. Two copies travel the same path on `MorphLayer`, the pill's look fading into the page's, while the real elements are hidden with an opacity mask until they land.

Hovering the page dots sets a flag that adds a little height and swaps the dots for `Controls/PageTabs`, the row of page icons. The row appears where the dots were and the island grows down around it.

## Pages

A page is a `UserControl` that derives from `Views/NotchPage`. It reports how big the notch should be through `PageWidth` and `PageHeight`, and can change them at any time (the music page widens when lyrics open). `IconGlyph` is its icon in the page icon row. `OnShown` and `OnHidden` tell it when to start and stop timers and animations.

### The file shelf

`Views/ShelfPage` holds files dragged onto the notch; `Services/ShelfService` keeps their paths (never copies) in `%APPDATA%\Notch\shelf.json`. The notch window, not the page, is the drop target: dragging files over the island opens it on the shelf, whatever mode it was in. Each file can be clicked to open it or dragged back out as an ordinary file drag, so the drop target chooses whether to copy or move it, like Explorer does. Files that were moved away drop off the shelf. While a file is being dragged out, the notch closes as soon as the pointer leaves it so the window underneath can take the drop. Thumbnails come from Explorer's own thumbnail cache through `Interop/ShellThumbnail`.

### Bluetooth audio

Windows has no public API to connect a paired pair of headphones. `Interop/BluetoothAudio` does what Windows' own Connect button does: each Bluetooth audio endpoint leads, through its device topology, to the driver's kernel-streaming filter, which accepts a one-shot reconnect or disconnect request. Endpoints are matched to Bluetooth devices by the container id they share.

### The tray

Shells such as Seelen UI hide the taskbar, and the tray goes with it. `Services/TrayIconService` uses ManagedShell's `NotificationArea`: it registers its own hidden `Shell_TrayWnd` window above Explorer's and broadcasts `TaskbarCreated`, so every app re-adds its icons and later updates go to Notch first. Each message is forwarded to Explorer's tray afterwards, so Explorer keeps working. `Views/TrayPage` sends clicks back to each app the way Explorer would, and closes the notch after a click so the app's menu isn't covered by the island. A left click waits one double-click time first. Stopping the service (the setting is off, or the app exits) destroys the window and broadcasts `TaskbarCreated` again, handing the icons back to Explorer.

### Adding a page

1. Create `Views/MyPage.xaml` with `<v:NotchPage ...>` as its root, and `MyPage.xaml.cs` deriving from `NotchPage`. Take `AppServices` in the constructor.
2. Lay it out at its full size (440 wide unless you set `PageWidth`). Set `PageHeight` and `IconGlyph`.
3. In `NotchWindow`, create it next to the other pages in the constructor and add it to the list in `UpdatePages`.
4. If it should be optional, add a switch to `AppSettings` and the settings window.

## Services

Services live in `Services/` and know nothing about the UI. `AppServices` creates them once and is handed to every view.

| Service | Source | Notes |
| --- | --- | --- |
| `MediaService` | Windows' system media controls | The same data as the volume flyout. Events arrive on a background thread. A missing cover is retried for a few seconds, because browsers supply theirs late. |
| `LyricsService` | lrclib.net | One search per song, cached in memory. Prefers synced lyrics whose length matches the track. |
| `LyricsSession` | `MediaService` + `LyricsService` | Whether lyrics are on, the current song's lyrics and the line being sung. Shared by the music page and the closed pill. |
| `AlbumColor` | The cover image | Groups pixels by hue and averages the most vivid group. |
| `NotificationService` | `UserNotificationListener` | Polls every 1.5 seconds, because the API's change event only works for packaged apps. |
| `PowerService` | `PowerManager` | Battery level, charging and charger state. Shown in the open notch by `Controls/BatteryIcon`, which turns the accent colour with a bolt while plugged in. |
| `VolumeService` | Core Audio (`Interop/CoreAudio.cs`) | Follows the default playback device and is called back when its volume changes. |
| `RadioService` | `Windows.Devices.Radios` | The Wi-Fi and Bluetooth on/off switches. |
| `DeviceService` | `DeviceWatcher` | Storage devices and connected Bluetooth devices. Opens them, and ejects drives through Explorer's own Eject command. |
| `FocusTimer` | A `DispatcherTimer` | Counts down against the clock, so it stays accurate if the UI is busy. |
| `StartupRegistration` | The registry's Run key | Per user; no admin rights. |
| `ShelfService` | `shelf.json` | The file shelf's paths. UI thread only. |
| `BrightnessService` | WMI (`WmiMonitorBrightness`), or DDC/CI (`Interop/MonitorBrightness`) | The built-in screen's brightness and its change events; the primary external monitor otherwise. Rapid changes from a drag are coalesced. |
| `TrayIconService` | ManagedShell's `NotificationArea` | The system tray's app icons, while the tray page is on. UI thread only. |
| `BluetoothService` | `DeviceWatcher` over Bluetooth association endpoints | Paired devices, and nearby ones while the Add device list is open. Pairs (with code confirmation), unpairs, and connects or disconnects audio devices through `Interop/BluetoothAudio`. |

Services may raise events on any thread. Views always switch to the UI thread with `Dispatcher.InvokeAsync` before touching controls.

## Settings

`Core/AppSettings` is a plain class saved as JSON by `Core/SettingsStore`. The settings window calls `SettingsStore.Update`, which saves and raises `Changed`. `NotchWindow.ApplySettings` and the pages listen and update live.

The accent colour is a brush resource named `AccentBrush`. `Core/Theme.ApplyAccent` replaces it, and everything that uses it through `DynamicResource` follows.

## Animation

The island moves on springs, as described above. Everything else (fades, page slides, lyric scrolling) is a timed animation started through `Core/Motion`, so they share the same curves. Both obey the animation speed setting.

- `Motion.Spring()`, a soft bounce, is used when something opens or grows.
- `Motion.Settle()`, no bounce, is used when something closes or shrinks.
- `Motion.To` animates from the property's current value, so an animation that interrupts another continues from where it was instead of jumping.

`Core/SpringEase` is the spring-shaped easing curve behind both. It is not the same thing as `Core/Spring`: the easing curve runs for a fixed time, the spring is simulated.

## Errors

A widget failing shouldn't close the notch. Unhandled UI exceptions are written to `%APPDATA%\Notch\crash.log` and the app carries on. Services catch their own failures (no network, no permission, an app closing mid-read) and fall back to an empty state.
