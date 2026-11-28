# NetPulse

A tiny live system monitor for Windows 11. By default it sits on your taskbar, just right of the weather widget, and looks like this:

```
↑  1.1 Mbps   CPU  22%
↓ 32.8 Mbps   RAM  74%
```

Hover over it to see every detail. It updates once per second and is light enough to leave running all day.

## Download and install

1. Download **NetPulse-Setup-x.y.z.exe** from the [latest release](https://github.com/najrul04/Netpulse/releases/latest).
2. Run it. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. This appears because the installer is not digitally signed.
3. Done. The NetPulse window opens, the bar appears on your taskbar, and it starts with Windows. You do not need to install .NET.

To remove it: Windows Settings → Apps → NetPulse → Uninstall.

### Renamed from NetSpeedMeter

NetPulse was called NetSpeedMeter up to version 1.0.2. Installing 1.1.0 or newer over it upgrades it in place:

- The old program, its shortcuts and its Apps entry are replaced by NetPulse.
- Your settings are copied from `%AppData%\NetSpeedMeter` to `%AppData%\NetPulse`. The old folder stays, in case you go back.
- "Start with Windows" moves to the new name.

One exception: if the old version ran as administrator with "Start with Windows" on, its startup task can only be removed with administrator rights. Use **Restart as administrator** in NetPulse once and it removes the old task. Until then, the old task fails silently at sign-in, because its program is gone.

The same applies to the staging channel (NetSpeedMeter Staging becomes NetPulse Staging).

## What it shows

- **Internet:** live download and upload speed. This is the traffic going through your network adapter right now, like the Task Manager network graph. It is not a speed test.
- **CPU:** usage % and temperature.
- **RAM:** usage %, and used GB / total GB.
- **GPU** (off by default): usage %, temperature, and video memory used / total.

The bar shows internet, CPU and RAM. Hover over it for temperatures and GB figures. Turn on GPU in Settings and a third column appears.

## Layouts

Pick one in Settings:

- **Compact** (default): two lines. Upload over download, CPU over RAM, then GPU if shown.
- **Horizontal:** everything on one row.
- **Vertical:** one reading group per row.

Each group (Network, CPU, RAM, GPU) can be hidden. The bar shrinks to fit.

## Dark and light mode

The app is dark by default. Pick **Dark**, **Light** or **System** under Theme in the app window or in Settings. **System** follows the Windows app colour setting (Settings → Personalization → Colors) and switches when you change it.

The theme covers the app window, Settings, the tray menu and the hover details. On the taskbar, the bar's text matches the taskbar's own colour, so it stays readable whatever theme you choose. The floating bar uses the app theme.

## Using it

- **Open NetPulse** from the Start menu or the desktop shortcut to get its window: live readings, the everyday options, and buttons for all settings, Restart as administrator and Exit. If it is already running, the window comes to the front.
- When Windows starts, only the bar and the tray icon appear. Open the window from the Start menu, the tray icon or the bar.
- **Sit on the taskbar** (on by default): the bar lives on the taskbar. Drag it sideways to move it. It hides while a fullscreen video or game is in front, like the taskbar does.
- Turn "Sit on the taskbar" off to get a floating panel you can drag anywhere.
- **Right-click** the bar or the tray icon for the menu.
- **Double-click** the bar to open the window.
- **Left-click** the tray icon to open the window. **Show bar** / **Hide bar** in the menu shows or hides the bar.
- **Click-through** lets clicks pass through the bar. Turn it off again from the tray icon menu.
- Closing the window or Settings does not quit the app. Use **Exit** in the window or the menu.

## Build and run

You need the .NET 10 SDK (or .NET 8 or newer):

```
winget install Microsoft.DotNet.SDK.10
```

Build and run from this folder:

```
dotnet build -c Release
dotnet run --project src/NetPulse -c Release
```

## Staging and production

There are two release channels:

| | Production | Staging |
|---|---|---|
| Name | NetPulse | NetPulse Staging |
| Exe | `NetPulse.exe` | `NetPulse.Staging.exe` |
| Icon | dark tile | amber tile |
| Settings folder | `%AppData%\NetPulse` | `%AppData%\NetPulse Staging` |
| Installer | `NetPulse-Setup-<version>.exe` | `NetPulse-Staging-Setup-<version>.exe` |

They never share settings, startup entries or the single-copy lock, so both can be installed and run at the same time. The staging tray tooltip starts with `[Staging]`.

Use staging to try a change on your own PC first. When it looks right, build production.

Pick the channel when building:

```
dotnet build src/NetPulse -c Release -p:Channel=Staging
dotnet build src/NetPulse -c Release -p:Channel=Production
```

Production is the default when no channel is given.

## Build the installer

One-time setup: install Inno Setup 6.

```
winget install JRSoftware.InnoSetup
```

Then, from this folder:

```
powershell -ExecutionPolicy Bypass -File .\build\build.ps1 -Channel Production
powershell -ExecutionPolicy Bypass -File .\build\build.ps1 -Channel Staging
```

The installer lands in `artifacts\production\` or `artifacts\staging\`.

- The version number comes from `<Version>` in `src\NetPulse\NetPulse.csproj`. Raise it before each release so the installer upgrades older copies.
- The app inside is self-contained. The PC you install it on does not need .NET.
- Add `-SkipInstaller` to build only the exe.

What the installer does:

- Installs for your user only, so no administrator prompt. Location: `%LocalAppData%\Programs\NetPulse`.
- Adds a Start menu shortcut, and a desktop shortcut if you tick it.
- **"Start NetPulse when Windows starts"** is ticked by default.
- Closes a running copy before upgrading, then starts the new one at the end.
- Uninstall (Settings → Apps) removes the app, its shortcuts and its startup entry. Your settings in `%AppData%` stay, in case you reinstall.

## Releasing on GitHub

GitHub builds the installers for you (`.github/workflows/build.yml`):

- **Every push to `staging`** builds a staging installer. Download it from the run's page under the **Actions** tab, in "Artifacts". It is kept for 14 days. Use it to test before releasing.
- **A version tag on `production`** builds the production installer and publishes it on the [Releases page](https://github.com/najrul04/Netpulse/releases).

To release a new version:

1. Merge the tested `staging` into `production`.
2. On `production`, raise `<Version>` in `src\NetPulse\NetPulse.csproj` (for example to `1.0.1`), then commit.
3. Push the branch, then tag and push the tag. The tag must be `v` plus the exact version:

```
git push
git tag v1.0.1
git push origin v1.0.1
```

The build refuses a tag that is not on `production` or does not match the version.

## Publish a single exe without an installer

```
dotnet publish src/NetPulse -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

This creates `publish/NetPulse.exe`, a single file of about 5 MB. It needs the .NET 10 Desktop Runtime on the PC that runs it.

## Temperature requirements

Temperatures need two things: administrator rights, and a kernel driver called **PawnIO**.

- **Why:** CPU temperature sensors sit behind special processor registers. Normal programs are not allowed to read them. Only a kernel driver can, and Windows only lets an administrator use it.
- **Which driver:** the hardware library this app uses (LibreHardwareMonitorLib 0.9.6) uses **PawnIO**. Older versions used a driver called WinRing0, which antivirus programs now flag. Version 0.9.6 has no WinRing0 code. It looks for PawnIO and checks whether PawnIO is installed.
- **You install it yourself.** The library carries small PawnIO "modules" but not the driver itself. Get PawnIO from its official website (pawnio.eu) and install it. NetPulse never installs a driver for you.
- **Without admin rights or the driver:** the app still runs normally. Every reading it can get is shown, and CPU temperature shows **n/a**. GPU temperature usually works without admin, because graphics drivers provide it directly.
- **To get temperatures:** use "Restart as administrator" in the tray menu or in Settings. Windows will ask for permission once.

Notes from checking the library on this PC:

- The library is used like this: create a `Computer` with only CPU, Memory (and GPU when shown) switched on, call `Open()` once, call `Update()` on the needed hardware every second, and call `Close()` on exit.
- Units: Load is %, Temperature is °C, Data is GB, SmallData is MB (used for video memory), Throughput is bytes per second.
- Without the driver, the library reports CPU temperature as 0 °C. The app treats that as "not available" and shows n/a.
- The PawnIO website could not be checked from this machine. Please confirm the download page yourself.

## Start with Windows

The installer turns this on by default. You can change it any time with "Start with Windows" in the tray menu or in Settings.

- **Normal run:** the app adds itself to your user's startup list (registry Run key).
- **Running as administrator:** the app creates a Task Scheduler task that starts it with administrator rights when you sign in. That way temperatures work after a restart without a UAC prompt. The task has no time limit and runs on battery too.
- Unticking removes both.
- If anything fails, you see the exact error message.

## Where files live

- Settings: `%AppData%\NetPulse\settings.json`
- Error log: `%AppData%\NetPulse\error.log` (kept under about 1 MB)

If the settings file is broken or missing, the app starts with defaults and writes a fresh file.

## Known limits

- **Exclusive fullscreen games:** the bar does not draw over them. It hides while any fullscreen app is in front.
- **Auto-hide taskbar:** when the taskbar hides, the docked bar stays where the taskbar was.
- **Two GPUs (for example a laptop or a desktop with integrated graphics):** the app picks the card with the most video memory. Choose another in Settings.
- **CPU usage** is measured as "time not idle". Task Manager's "Utility" figure also counts boost clock speed, so it can read a few points higher.
- **GPU usage** comes from the graphics driver's overall load. Task Manager shows its busiest engine instead, so the two can differ a little.
- **Missing sensors:** some hardware does not expose every sensor. Those readings show n/a.
- **Multiple monitors with different scaling:** the bar and Settings window were only tested on a single monitor.

## Privacy

The app makes no network requests. No telemetry, no update checks. It only reads counters on your own PC.

## Open source

NetPulse is free and open source under the [MIT licence](LICENSE), made by [Mohona Labs](https://www.mohonalabs.com). You are welcome to read the code, check what it does on your PC, and [report a bug or suggest an idea](https://github.com/najrul04/Netpulse/issues). Pull requests are welcome too; for anything large, please open an issue first so we can talk it through.
