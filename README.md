# SpanBar

**One row of apps across two Windows 11 displays.** SpanBar keeps the second screen clear until you run out of room. Your windows stay where you put them, and the clock and notification area stay on the right.

**[Download SpanBar.exe](https://github.com/syphonrr-glitch/SpanBar/releases/latest/download/SpanBar.exe)** · [Optional test app](https://github.com/syphonrr-glitch/SpanBar/releases/latest/download/SpanBarTest.exe) · [Release notes](https://github.com/syphonrr-glitch/SpanBar/releases/latest)

Use Windows 11 x64 with **display 2 on the left** and **primary display 1 on the right**. Keep the Windows taskbar visible at the bottom of display 1 only. Save `SpanBar.exe` in a folder you plan to keep and double-click it. No installer or build step is required. Both executables are unsigned.

To find SpanBar by name in Windows, right-click empty space on the bar and choose **Add to Start menu**. The tester has its own **Add to Start menu** button. Each shortcut points to the EXE you ran. **Start when I sign in** is a separate option for SpanBar.

![Two compact sample desktops. Eight app buttons fit on display 1. With eighteen, the first twelve move to display 2 and the remaining six continue on display 1.](docs/layout.png)

*Illustrated with sample apps and narrow desktops. Capacity depends on resolution, scaling and the width of the Windows tray.*

## How the row moves

1. **Everything fits.** Display 1 holds Start, Widgets and all the app buttons. Display 2 has its full desktop area.
2. **The row outgrows display 1.** The entire row moves to the left display, number 2. It fills from left to right and continues onto display 1. Start, Search and Widgets move with the beginning of the row.
3. **Both displays fill up.** The **…** button on display 1 lists the remaining windows. Close enough windows and the row returns to display 1 automatically.

The **More windows** flyout follows the light or dark taskbar theme. Choose a window by its title and icon, or use the arrow keys and Enter. Escape dismisses the menu.

## Using SpanBar

![A live preview of a sample photo window and a compact Notes label for an app that is pinned but closed.](docs/hover.png)

| Action | Result |
| --- | --- |
| Tap the Windows key | Start opens on the display with the Start button. Type to search on the same screen. |
| Drag an app button | Rearrange buttons, including across screens. SpanBar saves the order for the next session. |
| Hover over a button | A running window fades into view as a live preview. A closed app shows its name. |
| Click a preview or its × | Switch to that window or ask it to close. |
| Right-click an app | Open the Windows jump list when available. Basic app actions serve as a fallback. |
| Right-click empty space | Change startup, reset the order, access Windows settings or restore the original taskbar. |

Windows keeps its own pin order. When one app has multiple windows, SpanBar assigns their saved positions in opening order.

## Try overflow with test windows

Run **SpanBarTest.exe** alongside SpanBar. Each click adds **1**, **10** or **40** minimised windows with numbered icons. Add up to 100 and tap the Windows key as the row changes displays. Click a numbered button to restore that window and see its preview. **Close test windows** clears the samples. Exiting the tester also closes all its samples and leaves your other apps running.

## Supported setup

SpanBar 1.5 targets **Windows 11 x64** with a specific extended-desktop layout.

- Display **2** sits directly left of display **1**, which is primary.
- The standard Windows taskbar is at the bottom of display 1. Turn off **Show my taskbar on all displays** and **Automatically hide the taskbar**.
- The build script uses the 64-bit .NET Framework compiler and Windows Forms. It requires no NuGet packages.

If the display arrangement is incompatible, SpanBar leaves the standard taskbar in place. Windows updates can affect tray detection, pin matching and jump lists.

## Build both apps from source

Download the source with **Code → Download ZIP** and extract it, or clone the repository. Open PowerShell in the extracted project folder.

```powershell
.\Build.ps1
.\SpanBar.exe
```

The build produces `SpanBar.exe` and `SpanBarTest.exe`. The second command runs SpanBar for the current session. To start it automatically, right-click a blank spot on the bar and choose **Start when I sign in**. Keep the executable in a stable location because the startup shortcut points to it.

### Return to the Windows taskbar

Right-click an empty area and choose **Restore Windows taskbar and exit**. That also disables automatic startup. For temporary access, choose **Show Windows taskbar for 15 seconds**.

If you cannot reach the menu, run this command from the same folder as the executable.

```powershell
.\SpanBar.exe --restore
```

## Under the hood

SpanBar reserves space on the left display only while the extended row is visible. A second process limits the original taskbar to the tray area and restores its width when the main process exits. Windows Desktop Window Manager renders live thumbnails. Minimized apps can show the last frame, and protected apps may have blank previews.

The app stores its status and hashed button order in `%LOCALAPPDATA%\SpanBar`. It reads the current wallpaper for the taskbar tint and uses a solid colour when the wallpaper layout is unsupported or transparency is off.

Windows handles the Windows key and key combinations. SpanBar watches the Start and Search panels for movement during opening so it can keep them on the display with the Start button.

### Run the local checks

On a compatible two-display desktop, run the following from the build folder.

```powershell
Start-Process -FilePath .\SpanBar.exe -ArgumentList '--test', 'test' -Wait
Get-Content .\test\test.txt
```

The checks exercise 964 layouts, ordering across restarts, missing and reopened apps, and the hover animation curve. They also generate local bar previews with your actual app icons. The `test` folder is ignored by Git. Review any images before sharing them.
