# FPS Boost Pro (v1.2)

A Windows FPS and ping optimizer for low to mid-range PCs. C# / WPF / .NET 8.

## Build (2 minutes)
1. Install the **.NET 8 SDK** (https://dotnet.microsoft.com/download/dotnet/8.0) and open this folder.
2. Double-click `build.bat` (or run `dotnet publish -c Release -o dist`).
3. Your app is `dist\FpsBoostPro.exe`: one file, no install needed on other PCs. It asks for administrator rights because it changes Windows settings.

## Sharing it safely
Run `make-release.bat`. It builds a `release` folder that holds only `FpsBoostPro.exe`, and writes its SHA-256 to `release-hash.txt` (outside that folder). Give people only the exe plus the hash, and keep the project folder private. If you own a code-signing certificate, set `SIGN_PFX` and `SIGN_PASS` before running and the exe is signed too. A changed file will not match your hash, and a signed file shows your name instead of "Unknown publisher".

## What it does
- **Your PC**: scans CPU, GPU (integrated or dedicated, VRAM, driver age), RAM (stick count, single/dual channel), SSD/HDD, display, Wi-Fi/Ethernet, laptop or desktop. Rates the PC as Low, Mid-Low or Mid and explains what is actually holding FPS back.
- **Boost**: 18 tweaks grouped Safe / Test it / Advanced, pre-ticked for your PC, with honest gain estimates. One-click "Apply recommended" on the Your PC page.
- **Memory**: shows the apps using the most RAM and closes the ones you tick (Windows, drivers, security, anti-cheat, launchers and games are never listed).
- **Games**: 14 profiles (Valorant, Fortnite, Minecraft, Roblox, CS2, Apex, League, GTA V, Genshin, Rocket League, Overwatch 2, Dota 2, PUBG, Warzone). Each sets CPU priority through a built-in Windows setting, uses the dedicated GPU on dual-GPU PCs, and shows recommended in-game settings for your tier.
- **Startup apps**: disables startup apps the way Task Manager does. School tools (Canva, Google, Chrome, Teams, Zoom, Office, OneDrive), drivers and security are locked as "Keep".
- **Network**: 30-ping test with graph, jitter and loss, plus a "Use my router" button to tell Wi-Fi problems from internet problems.

## What actually helps (and what does not)
Independent tests show software boosters give roughly 0 to 10% FPS, mostly better 1% lows. Only tweaks with evidence are included, and gains are labelled honestly.

| Item | Evidence | In the app |
|---|---|---|
| Dual-channel RAM | Tom's Hardware: single-channel up to 46% slower on an APU. PC Gamer: 3 to 16% avg FPS and up to 26% in 1% lows on a discrete GPU | Detected and explained |
| RAM speed (XMP/EXPO) | Tom's Hardware: about 15 to 37% on integrated graphics | Warns if RAM runs below its rated speed |
| Memory Integrity off | Tom's Hardware: up to 5% (10% in one game) on a fast PC | Advanced, opt-in, security warning |
| Freeing RAM | One test: 3 to 6 FPS on a low-RAM PC | Memory tab |
| Power plan | Helps laptops and older CPUs, small on new desktops | Safe |
| Timer resolution key | Microsoft documents the behavior; no benchmarks for the key | Windows 11 desktops only, opt-in |
| HAGS | Gamers Nexus and Tom's Hardware: about zero net effect | Opt-in test, Windows 10 2004+ |
| Game Mode | Within measurement noise | Left on |
| SysMain off | No gain on a modern PC, slower app launches on a weak one | Not included |
| Network registry packs, service disabling, RAM and registry cleaners | No solid evidence | Not included |

## Windows 10 and 11
Each tweak declares which Windows builds it supports and the app hides the rest (the log says how many). Examples: the timer fix is Windows 11 only, HAGS needs Windows 10 version 2004 or newer. Background-app blocking uses Microsoft's documented policy, which works on both. Policy-based tweaks can make Windows Settings show "managed by your organization". Undo removes them.

## Safety design (why it should not corrupt or crash a PC)
- A Windows restore point is requested before the first change.
- Every registry value is backed up to `C:\ProgramData\FpsBoostPro\undo.json` BEFORE it is changed. "Undo all" restores the exact originals, even after a restart.
- It never deletes system files, never edits game files, never touches game memory, never installs drivers, never disables Windows Defender or Update, and has no registry "cleaner".
- Temp cleanup only removes temp files older than 2 days.
- Weak PCs automatically get an animation-free UI. Nothing runs in the background; the app does no work when idle.

## Known limits in v1
- v1.1 changes were not compiled or run on a real PC (written without a Windows toolchain). Expect to fix a few small compile or runtime issues on first build and send the error lines back.
- Closing apps in the Memory tab cannot be undone.
- No live CPU/GPU temperature (needs LibreHardwareMonitor).
- No tray helper that auto-applies on game launch (planned next).
- Startup-folder shortcuts are not scanned yet, only the Run registry keys.
- Fortnite/Valorant and similar games use anti-cheat. This app only changes Windows settings, but test with one game first.
