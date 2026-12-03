# Snapper

Rectangle-style drag-to-snap for Windows 11. Drag a window by its title bar to a screen edge; a translucent footprint previews where it will land, and releasing the mouse snaps it there.

| Drag the cursor to | Window becomes |
|---|---|
| Left or right edge | Left or right half |
| Top edge | Maximized |
| A corner | Quarter in that corner |
| Left or right edge, just below / above a corner | Top / bottom half |
| Bottom edge, left / center / right third | That third |
| Bottom left or right third, then along to bottom center | First / last two thirds |

Press Esc during a drag to cancel. Resizing from a border never snaps.

## Why

Windows 11 Snap covers halves and quarters, but has no drag target for thirds or two-thirds, which is what makes wide screens usable. Some layouts Snapper makes one drag away:

- **Ultrawide monitor:** three windows side by side, each a bottom-edge third; or a main window on two thirds with chat or docs on the remaining third.
- **Coding:** editor on the first two thirds, terminal or browser on the last third.
- **Reading and writing:** source on the left half, notes on the right.
- **Monitoring:** four dashboards, one per corner.

## Setup

Tested on Windows 11 (build 26200). Nothing to install: the build uses the C# compiler that ships with .NET Framework 4.8.

```powershell
git clone https://github.com/thedirtypeach/Snapper.git
cd Snapper
.\build.ps1          # -> bin\Snapper.exe
.\bin\Snapper.exe
```

Snapper runs in the tray. Its menu:

- **Snap on drag** - pause and resume snapping.
- **Start with Windows** - adds or removes Snapper from your sign-in startup apps (`HKCU\...\CurrentVersion\Run`).
- **Exit**

While enabled, Snapper turns off Windows' own drag-to-edge docking (`SPI_SETDOCKMOVING`), which would otherwise race it on every drop, and restores it when paused or closed. The change is not saved to the user profile, so signing out restores it even if Snapper crashes. `Win+Arrow` snapping is unaffected. If Windows' layout bar gets in the way when dragging to the top, uncheck "Show snap layouts when I drag a window to the top of my screen" in Settings > System > Multitasking > Snap windows.

Snap area sizes live in `src/Zones.cs` (`EdgeMargin`, `CornerSize`, `HalfBandSize`, in 96-DPI pixels; scaled per monitor).

## Limits

- Windows of elevated (admin) apps cannot be snapped unless Snapper also runs elevated.
- Only resizable windows snap.
- The footprint appears and moves instantly; there is no animation.

## Test

```powershell
.\test.ps1                 # zone geometry
.\test.ps1 -EndToEnd       # real drags against a running Snapper; moves the mouse for ~20 s
```

The end-to-end test assumes a 5120x1440 primary monitor (the drag waypoints are hard-coded).

## Attribution

Snapper's snap areas and footprint are modeled on [Rectangle](https://github.com/rxhanson/Rectangle) ([rectangleapp.com](https://rectangleapp.com)) by Ryan Hanson, the macOS window manager, itself based on [Spectacle](https://github.com/eczarny/spectacle) by Eric Czarny. The drag targets follow Rectangle's snap-area table, and the 5 px edge margin, 0.3 footprint opacity and 2 px footprint border follow its documented defaults. Snapper contains no Rectangle code; it is an independent Windows implementation. Rectangle is MIT licensed. Rectangle is the name of that project; Snapper is not affiliated with or endorsed by it.

## License

[MIT](LICENSE)
