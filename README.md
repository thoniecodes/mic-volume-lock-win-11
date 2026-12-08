<p align="center">
  <img src="assets/icon-locked.svg" alt="Mic Volume Lock Icon" width="72" height="72" />
</p>

<h1 align="center">Mic Volume Lock</h1>

<p align="center">
  Stop Windows apps and WebRTC from automatically lowering your microphone volume.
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

Even when you uncheck **"Allow applications to take exclusive control of this device"** in Windows Sound Settings, apps built on Chromium, Electron, or WebRTC (such as Chrome, Edge, Discord, Zoom, Google Meet, Gemini, and Antigravity) can still lower your Windows microphone gain through Automatic Gain Control (AGC) over the shared Core Audio API.

Windows 10 and 11 do not include a built-in option to lock the microphone volume slider. Mic Volume Lock runs quietly in your system tray and restores your chosen volume the moment any app tries to change it.

## Features

- **Event-driven locking:** Hooks directly into Windows Core Audio (`IAudioEndpointVolumeCallback`). It uses close to 0% CPU and around 10 to 15 MB of RAM.
- **Hardware mute friendly:** Locks only the input volume level (gain). Your physical mute button continues to work normally.
- **USB hot-plug support:** Automatically re-attaches if you unplug and reconnect your USB microphone, or if you switch your default input device.
- **Easy pause:** Double-click or right-click the tray icon to pause the lock whenever you want to adjust the slider manually in Windows Settings.
- **Optional Windows startup:** Toggle auto-start on login directly from the tray menu.
- **No external dependencies:** Compiled with the built-in Windows `.NET Framework 4.x` compiler (`csc.exe`). No installer, no background service, and no telemetry.

## Tray Icon States

| Icon | State | Description |
| :---: | :--- | :--- |
| <img src="assets/icon-locked.svg" width="28" height="28" alt="Locked" /> | **Locked (Active)** | Your microphone volume is locked at the target percentage. |
| <img src="assets/icon-paused.svg" width="28" height="28" alt="Paused" /> | **Paused** | Locking is paused so you can adjust the slider in Windows Settings. |

---

## Quick Start

1. Download **`MicVolumeLock.exe`** from the [Releases](https://github.com/thoniecodes/mic-volume-lock-win-11/releases) page, or [build it from source](#build-from-source).
2. Move it to a permanent folder, such as `D:\Tools\MicVolumeLock`.
3. Double-click **`MicVolumeLock.exe`** to run it.
   > **Note on Windows SmartScreen:** Because this executable is not signed with a paid certificate, Windows may show *"Windows protected your PC"*. Click **More info**, then **Run anyway**, or compile the binary yourself using `build.ps1`.
4. Look for the green microphone icon <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" /> in your **System Tray** at the bottom-right corner of the taskbar.

### System Tray Icon Not Showing? (Windows 11)

Windows 11 hides new tray icons inside the overflow arrow (`^`) by default. To keep the <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" /> **MicVolumeLock** icon visible on the taskbar:

1. Open **Start (Windows)**, search for **Settings**, and open it.
2. Go to **Personalization** > **Taskbar**.
3. Expand **Other system tray icons**.
4. Find **`MicVolumeLock.exe`** (with the green microphone icon <img src="assets/icon-locked.svg" width="16" height="16" alt="Locked" />) and switch it **On**.

---

## Controls (Right-Click Menu)

- **Jeda Kunci / Aktifkan Kunci** (or double-click the tray icon): Pause or resume volume locking.
- **Kunci di Volume Windows Saat Ini:** Read the current Windows microphone volume and lock it immediately.
- **Atur Target Volume:** Pick a preset (`100%`, `95%`, `90%`, down to `50%`) or enter a **Custom (%)** value. The active value is marked with a checkmark.
- **Jalankan saat Windows Startup:** Add or remove the app from `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Keluar:** Release all audio hooks cleanly and exit.

Your target volume and lock state are saved locally in `config.ini` next to the executable.

---

## Build from Source

You do not need Visual Studio or the .NET SDK. Windows already includes the `.NET Framework 4.x` C# compiler (`csc.exe`).

```powershell
git clone https://github.com/thoniecodes/mic-volume-lock-win-11.git
cd mic-volume-lock-win-11
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

You can verify default microphone detection from the terminal:

```powershell
.\MicVolumeLock.exe --test
```

---

## How It Works and Privacy

- Uses Windows Core Audio COM interfaces (`IMMDeviceEnumerator`, `IMMDevice`, `IAudioEndpointVolume`, and `IAudioEndpointVolumeCallback`).
- When another app changes the microphone volume, `OnNotify` triggers immediately and dispatches the volume restore off the WASAPI notification thread to avoid COM deadlocks.
- All unmanaged COM objects (`Marshal.ReleaseComObject`) and Win32 GDI icon handles (`DestroyIcon`) are explicitly released to avoid memory or handle leaks.
- Runs 100% offline with zero network calls, zero analytics, and zero third-party libraries.

---

## FAQ

**I moved `MicVolumeLock.exe` to another folder after enabling Startup. What should I do?**  
Open `MicVolumeLock.exe` from the new location, then uncheck and re-check *"Jalankan saat Windows Startup"* in the tray menu. That updates the Registry entry to the new path.

**Does this only work for a specific microphone brand?**  
No. It locks whichever microphone is set as your Windows **Default Input Device**, and follows automatically if you switch devices.

---

## License

Released under the [MIT License](LICENSE).
