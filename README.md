<p align="center">
  <img src="assets/icon-locked.svg" alt="Mic Volume Lock Icon" width="72" height="72" />
</p>

<h1 align="center">Mic Volume Lock</h1>

<p align="center">
  <strong>Stop Windows apps &amp; WebRTC from auto-lowering your microphone volume.</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/OS-Windows%2010%20%2F%2011-0078D6?logo=windows&logoColor=white" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x%20(Built--in)-512BD4" alt=".NET Framework" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-22C55E" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Network-100%25%20Offline-10B981" alt="100% Offline" />
  <img src="https://img.shields.io/badge/License-MIT-blue" alt="MIT License" />
</p>

---

## Why This Exists

Even after unchecking **"Allow applications to take exclusive control of this device"** in Windows Sound Settings, apps built on **Chromium / Electron / WebRTC** (Chrome, Edge, Discord, Zoom, Google Meet, Gemini, Antigravity, etc.) can still adjust your Windows microphone gain slider through **Automatic Gain Control (AGC)** using the shared-mode Core Audio API.

Windows 10/11 has no built-in toggle to lock your microphone volume slider. **Mic Volume Lock** solves this with a tiny, event-driven System Tray utility that instantly restores your chosen microphone volume the millisecond any app tries to change it.

## Features

- **Instant Event-Driven Lock** — Hooks directly into Windows Core Audio (`IAudioEndpointVolumeCallback`). Near-0% CPU usage and ~10–15 MB RAM.
- **Hardware Mute Friendly** — Locks only the input **volume level (gain)**; your physical mic mute button still works normally.
- **USB Hot-Plug Resilient** — Automatically re-attaches if you unplug/replug your USB microphone or switch the default input device.
- **Pause Anytime** — Double-click or right-click the tray icon to pause locking whenever *you* want to adjust the slider in Windows Settings.
- **Optional Windows Startup** — One-click toggle to launch automatically with Windows.
- **Zero External Dependencies** — Built with native Windows `.NET Framework 4.x` (`csc.exe`). No installers, no background services, no telemetry.

## Tray Icon States

| Icon | State | Description |
| :---: | :--- | :--- |
| <img src="assets/icon-locked.svg" width="28" height="28" alt="Locked" /> | **Locked (Active)** | Microphone volume is actively locked at your target percentage. |
| <img src="assets/icon-paused.svg" width="28" height="28" alt="Paused" /> | **Paused** | Lock is paused so you can freely adjust the slider in Windows Settings. |

---

## Quick Start

1. Download **`MicVolumeLock.exe`** from the [Releases](https://github.com/thoniecodes/mic-volume-lock-win-11/releases) page (or [build it yourself](#build-from-source)).
2. Place it in a permanent folder (for example: `D:\Tools\MicVolumeLock`).
3. Double-click **`MicVolumeLock.exe`**.
   > **Note (Windows SmartScreen):** Because this is an unsigned open-source binary, Windows may display *"Windows protected your PC"*. Click **More info** → **Run anyway**, or compile directly from source using `build.ps1`.
4. Look for the green microphone icon <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" /> in your **System Tray** (bottom-right of the taskbar).

### System Tray Icon Not Showing? (Windows 11)

By default, Windows 11 hides new tray icons inside the overflow arrow (`^`) on the taskbar. To keep the <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" /> **MicVolumeLock** icon always visible:

1. Open **Start (Windows)** → search and open **Settings**.
2. Go to **Personalization** → **Taskbar**.
3. Expand **Other system tray icons**.
4. Find **`MicVolumeLock.exe`** (with the green microphone icon <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" />) and toggle it **On**.

---

## Controls (Right-Click Menu)

- **Jeda Kunci / Aktifkan Kunci** *(or double-click the tray icon)* — Pause or resume volume locking.
- **Kunci di Volume Windows Saat Ini** — Reads your current Windows microphone volume and locks it immediately.
- **Atur Target Volume** — Choose a preset (`100%`, `95%`, `90%`, ..., `50%`) or enter a **Custom (%)** value.
- **Jalankan saat Windows Startup** — Adds/removes the app in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Keluar** — Cleanly releases all audio hooks and exits.

Your last target volume and lock state are saved locally in `config.ini` next to the executable.

---

## Build from Source

No Visual Studio or .NET SDK installation is required — Windows already includes the `.NET Framework 4.x` C# compiler (`csc.exe`).

```powershell
git clone https://github.com/thoniecodes/mic-volume-lock-win-11.git
cd mic-volume-lock-win-11
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

You can also test default microphone detection from the terminal:

```powershell
.\MicVolumeLock.exe --test
```

---

## How It Works & Privacy

- Uses Windows Core Audio COM interfaces (`IMMDeviceEnumerator`, `IMMDevice`, `IAudioEndpointVolume`, and `IAudioEndpointVolumeCallback`).
- When another application modifies the microphone volume, `OnNotify` fires immediately and dispatches a volume restore off the WASAPI notification thread (avoiding COM reentrancy deadlocks).
- All unmanaged COM references (`Marshal.ReleaseComObject`) and Win32 GDI icon handles (`DestroyIcon`) are explicitly cleaned up to prevent memory or handle leaks.
- **100% Offline:** Zero network requests, zero analytics, zero third-party libraries.

---

## FAQ

**Q: I moved `MicVolumeLock.exe` to another folder after enabling Startup. What should I do?**  
A: Launch `MicVolumeLock.exe` from the new location, then **uncheck and re-check** *"Jalankan saat Windows Startup"* in the tray menu so the Registry path updates automatically.

**Q: Does it lock a specific microphone brand?**  
A: No. It automatically locks whichever microphone is set as your Windows **Default Input Device**, and seamlessly follows if you switch devices.

---

## License

Released under the [MIT License](LICENSE).
