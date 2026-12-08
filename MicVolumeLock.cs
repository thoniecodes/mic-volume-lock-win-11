using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MicVolumeLock
{
    #region Windows Core Audio COM Interop

    enum EDataFlow
    {
        eRender = 0,
        eCapture = 1,
        eAll = 2
    }

    enum ERole
    {
        eConsole = 0,
        eMultimedia = 1,
        eCommunications = 2
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AUDIO_VOLUME_NOTIFICATION_DATA
    {
        public Guid guidEventContext;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bMuted;
        public float fMasterVolume;
        public uint nChannels;
        public float afChannelVolumes;
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorComObject
    {
    }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out IntPtr ppDevices);
        [PreserveSig]
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);
        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        [PreserveSig]
        int OpenPropertyStore(uint stgmAccess, out IntPtr ppProperties);
        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        [PreserveSig]
        int GetState(out uint pdwState);
    }

    [Guid("657804FA-D6AD-4496-8A60-352752AF4F89")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolumeCallback
    {
        [PreserveSig]
        int OnNotify(IntPtr pNotifyData);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig]
        int RegisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig]
        int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig]
        int GetChannelCount(out uint pnChannelCount);
        [PreserveSig]
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        [PreserveSig]
        int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);
        [PreserveSig]
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig]
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        [PreserveSig]
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        [PreserveSig]
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        [PreserveSig]
        int GetVolumeStepInfo(out uint pnStep, out uint pnStepCount);
        [PreserveSig]
        int VolumeStepUp(ref Guid pguidEventContext);
        [PreserveSig]
        int VolumeStepDown(ref Guid pguidEventContext);
        [PreserveSig]
        int QueryHardwareSupport(out uint pdwHardwareSupportMask);
        [PreserveSig]
        int GetVolumeRange(out float pflVolumeMindB, out float pflVolumeMaxdB, out float pflVolumeIncrementdB);
    }

    #endregion

    class MicVolumeMonitor : IAudioEndpointVolumeCallback, IDisposable
    {
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private const uint CLSCTX_ALL = 23;
        private Guid _appEventContext = new Guid("E4B5A7C1-9D32-4F88-B210-123456789ABC");

        private readonly object _sync = new object();
        private IMMDeviceEnumerator _enumerator;
        private IMMDevice _device;
        private IAudioEndpointVolume _endpointVolume;
        private string _currentDeviceId;

        public float TargetVolume { get; set; }
        public bool IsLocked { get; set; }
        public int BlockedCount { get; private set; }

        public event Action<int> OnBlockedChange;

        public MicVolumeMonitor()
        {
            _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            AttachDefaultDevice();
        }

        public bool AttachDefaultDevice()
        {
            lock (_sync)
            {
                IMMDevice newDevice = null;
                bool transferredOwnership = false;
                try
                {
                    int hr = _enumerator.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out newDevice);
                    if (hr != 0 || newDevice == null)
                    {
                        DetachCurrentDevice();
                        return false;
                    }

                    string newId;
                    hr = newDevice.GetId(out newId);
                    if (hr != 0)
                    {
                        return false;
                    }

                    if (_endpointVolume != null && string.Equals(_currentDeviceId, newId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    DetachCurrentDevice();

                    Guid iid = IID_IAudioEndpointVolume;
                    object obj;
                    hr = newDevice.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null)
                    {
                        return false;
                    }

                    _device = newDevice;
                    transferredOwnership = true;
                    _currentDeviceId = newId;
                    _endpointVolume = (IAudioEndpointVolume)obj;
                    _endpointVolume.RegisterControlChangeNotify(this);
                    return true;
                }
                catch
                {
                    return false;
                }
                finally
                {
                    if (!transferredOwnership && newDevice != null)
                    {
                        try { Marshal.ReleaseComObject(newDevice); } catch { }
                    }
                }
            }
        }

        private void DetachCurrentDevice()
        {
            if (_endpointVolume != null)
            {
                try { _endpointVolume.UnregisterControlChangeNotify(this); } catch { }
                try { Marshal.ReleaseComObject(_endpointVolume); } catch { }
                _endpointVolume = null;
            }
            if (_device != null)
            {
                try { Marshal.ReleaseComObject(_device); } catch { }
                _device = null;
            }
            _currentDeviceId = null;
        }

        public float GetCurrentVolume()
        {
            lock (_sync)
            {
                if (_endpointVolume == null) AttachDefaultDevice();
                if (_endpointVolume == null) return -1f;

                float level;
                if (_endpointVolume.GetMasterVolumeLevelScalar(out level) == 0)
                    return level;
                return -1f;
            }
        }

        public void EnforceTargetVolume()
        {
            lock (_sync)
            {
                if (!IsLocked) return;
                if (_endpointVolume == null) AttachDefaultDevice();
                if (_endpointVolume == null) return;

                float current;
                if (_endpointVolume.GetMasterVolumeLevelScalar(out current) == 0)
                {
                    if (Math.Abs(current - TargetVolume) > 0.005f)
                    {
                        Guid ctx = _appEventContext;
                        _endpointVolume.SetMasterVolumeLevelScalar(TargetVolume, ref ctx);
                    }
                }
            }
        }

        public void SetVolumeDirectly(float level)
        {
            lock (_sync)
            {
                if (_endpointVolume == null) AttachDefaultDevice();
                if (_endpointVolume == null) return;

                Guid ctx = _appEventContext;
                _endpointVolume.SetMasterVolumeLevelScalar(level, ref ctx);
            }
        }

        // Called by Windows Audio Engine immediately whenever ANY app changes mic volume
        public int OnNotify(IntPtr pNotifyData)
        {
            try
            {
                if (!IsLocked || pNotifyData == IntPtr.Zero)
                    return 0;

                AUDIO_VOLUME_NOTIFICATION_DATA data =
                    (AUDIO_VOLUME_NOTIFICATION_DATA)Marshal.PtrToStructure(pNotifyData, typeof(AUDIO_VOLUME_NOTIFICATION_DATA));

                if (data.guidEventContext == _appEventContext)
                    return 0;

                if (Math.Abs(data.fMasterVolume - TargetVolume) > 0.005f)
                {
                    // Dispatch off the WASAPI notification thread to avoid COM reentrancy deadlock
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        EnforceTargetVolume();
                        BlockedCount++;
                        var handler = OnBlockedChange;
                        if (handler != null) handler(BlockedCount);
                    });
                }
            }
            catch
            {
                // Keep callback exception-safe
            }
            return 0;
        }

        public void Dispose()
        {
            lock (_sync)
            {
                DetachCurrentDevice();
                if (_enumerator != null)
                {
                    try { Marshal.ReleaseComObject(_enumerator); } catch { }
                    _enumerator = null;
                }
            }
        }
    }

    class TrayAppContext : ApplicationContext
    {
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupAppName = "MicVolumeLock";

        private readonly string _configPath;
        private readonly MicVolumeMonitor _monitor;
        private readonly NotifyIcon _trayIcon;
        private readonly System.Windows.Forms.Timer _deviceWatchTimer;

        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _toggleLockItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly Dictionary<int, ToolStripMenuItem> _presetItems = new Dictionary<int, ToolStripMenuItem>();
        private readonly ToolStripMenuItem _customVolumeItem;
        private readonly Icon _iconLocked;
        private readonly Icon _iconPaused;

        public TrayAppContext()
        {
            _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");
            _monitor = new MicVolumeMonitor();

            LoadConfig();

            _iconLocked = CreateTrayIcon(Color.FromArgb(34, 197, 94), true);   // Green = Locked
            _iconPaused = CreateTrayIcon(Color.FromArgb(245, 158, 11), false); // Amber = Paused

            var menu = new ContextMenuStrip();

            _statusItem = new ToolStripMenuItem { Enabled = false };
            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());

            _toggleLockItem = new ToolStripMenuItem();
            _toggleLockItem.Click += (s, e) => ToggleLock();
            menu.Items.Add(_toggleLockItem);

            var captureCurrentItem = new ToolStripMenuItem("Kunci di Volume Windows Saat Ini");
            captureCurrentItem.Click += (s, e) => CaptureCurrentVolume();
            menu.Items.Add(captureCurrentItem);

            var presetMenu = new ToolStripMenuItem("Atur Target Volume");
            int[] presets = { 100, 95, 90, 85, 80, 75, 70, 60, 50 };
            foreach (int p in presets)
            {
                int val = p;
                var item = new ToolStripMenuItem(val + "%");
                item.Click += (s, e) => SetTargetPercent(val);
                _presetItems[val] = item;
                presetMenu.DropDownItems.Add(item);
            }
            presetMenu.DropDownItems.Add(new ToolStripSeparator());
            _customVolumeItem = new ToolStripMenuItem("Custom (%)...");
            _customVolumeItem.Click += (s, e) => PromptCustomVolume();
            presetMenu.DropDownItems.Add(_customVolumeItem);
            menu.Items.Add(presetMenu);

            menu.Items.Add(new ToolStripSeparator());

            _startupItem = new ToolStripMenuItem("Jalankan saat Windows Startup")
            {
                CheckOnClick = false,
                Checked = IsStartupEnabled()
            };
            _startupItem.Click += (s, e) => ToggleStartup();
            menu.Items.Add(_startupItem);

            var exitItem = new ToolStripMenuItem("Keluar");
            exitItem.Click += (s, e) => ExitApplication();
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ToggleLock();

            _monitor.OnBlockedChange += count =>
            {
                try
                {
                    if (_trayIcon.ContextMenuStrip != null && _trayIcon.ContextMenuStrip.IsHandleCreated)
                    {
                        _trayIcon.ContextMenuStrip.BeginInvoke(new Action(UpdateUI));
                    }
                }
                catch { }
            };

            if (_monitor.IsLocked)
            {
                _monitor.EnforceTargetVolume();
            }

            UpdateUI();

            // Periodically verify default mic (handles USB unplug/replug or default device switch)
            _deviceWatchTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            _deviceWatchTimer.Tick += (s, e) =>
            {
                _monitor.AttachDefaultDevice();
                if (_monitor.IsLocked)
                {
                    _monitor.EnforceTargetVolume();
                }
            };
            _deviceWatchTimer.Start();

            _trayIcon.ShowBalloonTip(
                2500,
                "Mic Volume Lock Aktif",
                string.Format("Volume mikrofon dikunci di {0}%. Klik kanan ikon di System Tray untuk mengatur.", GetTargetPercent()),
                ToolTipIcon.Info);
        }

        private int GetTargetPercent()
        {
            return (int)Math.Round(_monitor.TargetVolume * 100f);
        }

        private void ToggleLock()
        {
            _monitor.IsLocked = !_monitor.IsLocked;
            if (_monitor.IsLocked)
            {
                _monitor.EnforceTargetVolume();
            }
            SaveConfig();
            UpdateUI();
        }

        private void CaptureCurrentVolume()
        {
            float current = _monitor.GetCurrentVolume();
            if (current >= 0f)
            {
                _monitor.TargetVolume = (float)Math.Round(current, 2);
                _monitor.IsLocked = true;
                _monitor.EnforceTargetVolume();
                SaveConfig();
                UpdateUI();
            }
        }

        private void SetTargetPercent(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            _monitor.TargetVolume = percent / 100f;
            _monitor.IsLocked = true;
            _monitor.SetVolumeDirectly(_monitor.TargetVolume);
            SaveConfig();
            UpdateUI();
        }

        private void PromptCustomVolume()
        {
            using (var form = new Form())
            {
                form.Text = "Atur Target Volume";
                form.Width = 280;
                form.Height = 140;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterScreen;
                form.MaximizeBox = false;
                form.MinimizeBox = false;

                var label = new Label { Left = 16, Top = 16, Width = 230, Text = "Masukkan target volume (0 - 100%):" };
                var numeric = new NumericUpDown
                {
                    Left = 16,
                    Top = 40,
                    Width = 100,
                    Minimum = 0,
                    Maximum = 100,
                    Value = GetTargetPercent()
                };
                var okBtn = new Button { Text = "Kunci", Left = 128, Top = 38, Width = 110, DialogResult = DialogResult.OK };
                form.Controls.Add(label);
                form.Controls.Add(numeric);
                form.Controls.Add(okBtn);
                form.AcceptButton = okBtn;

                if (form.ShowDialog() == DialogResult.OK)
                {
                    SetTargetPercent((int)numeric.Value);
                }
            }
        }

        private void UpdateUI()
        {
            int pct = GetTargetPercent();
            if (_monitor.IsLocked)
            {
                _trayIcon.Icon = _iconLocked;
                _trayIcon.Text = string.Format("Mic Lock: AKTIF ({0}%)", pct);
                _statusItem.Text = string.Format("Status: TERKUNCI di {0}% (Blokir: {1}x)", pct, _monitor.BlockedCount);
                _toggleLockItem.Text = "Jeda Kunci (Pause agar bisa ubah di Settings)";
            }
            else
            {
                _trayIcon.Icon = _iconPaused;
                _trayIcon.Text = string.Format("Mic Lock: DIJEDA (Target {0}%)", pct);
                _statusItem.Text = string.Format("Status: DIJEDA (Target {0}%)", pct);
                _toggleLockItem.Text = "Aktifkan Kunci Volume";
            }

            bool matchedPreset = false;
            foreach (var kvp in _presetItems)
            {
                bool isCurrent = (kvp.Key == pct);
                kvp.Value.Checked = isCurrent;
                if (isCurrent) matchedPreset = true;
            }

            _customVolumeItem.Checked = !matchedPreset;
            _customVolumeItem.Text = matchedPreset
                ? "Custom (%)..."
                : string.Format("Custom ({0}%)...", pct);
        }

        private void LoadConfig()
        {
            float current = _monitor.GetCurrentVolume();
            _monitor.TargetVolume = current >= 0f ? (float)Math.Round(current, 2) : 1.0f;
            _monitor.IsLocked = true;

            if (!File.Exists(_configPath))
            {
                SaveConfig();
                return;
            }

            try
            {
                foreach (string line in File.ReadAllLines(_configPath))
                {
                    var parts = line.Split('=');
                    if (parts.Length != 2) continue;
                    string key = parts[0].Trim();
                    string val = parts[1].Trim();

                    if (key == "TargetPercent")
                    {
                        int p;
                        if (int.TryParse(val, out p))
                            _monitor.TargetVolume = Math.Max(0, Math.Min(100, p)) / 100f;
                    }
                    else if (key == "IsLocked")
                    {
                        bool locked;
                        if (bool.TryParse(val, out locked))
                            _monitor.IsLocked = locked;
                    }
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                string content = string.Format("TargetPercent={0}\r\nIsLocked={1}\r\n", GetTargetPercent(), _monitor.IsLocked);
                File.WriteAllText(_configPath, content);
            }
            catch { }
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                {
                    if (key == null) return false;
                    var val = key.GetValue(StartupAppName) as string;
                    return !string.IsNullOrEmpty(val);
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key == null) return;
                    if (IsStartupEnabled())
                    {
                        key.DeleteValue(StartupAppName, false);
                        _startupItem.Checked = false;
                    }
                    else
                    {
                        key.SetValue(StartupAppName, "\"" + Application.ExecutablePath + "\"");
                        _startupItem.Checked = true;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Gagal mengatur startup: " + ex.Message, "Mic Volume Lock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private Icon CreateTrayIcon(Color bgColor, bool locked)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var bgBrush = new SolidBrush(bgColor))
                {
                    g.FillEllipse(bgBrush, 2, 2, 28, 28);
                }

                using (var whitePen = new Pen(Color.White, 2.5f))
                using (var whiteBrush = new SolidBrush(Color.White))
                {
                    // Simple mic capsule
                    g.FillRectangle(whiteBrush, 13, 8, 6, 10);
                    g.FillEllipse(whiteBrush, 13, 6, 6, 5);
                    g.FillEllipse(whiteBrush, 13, 15, 6, 5);

                    // Mic stand arc & base
                    g.DrawArc(whitePen, 9, 11, 14, 11, 0, 180);
                    g.DrawLine(whitePen, 16, 22, 16, 26);
                    g.DrawLine(whitePen, 12, 26, 20, 26);

                    if (!locked)
                    {
                        // Diagonal slash when paused
                        using (var slashPen = new Pen(Color.FromArgb(120, 20, 20), 2.5f))
                        {
                            g.DrawLine(slashPen, 7, 7, 25, 25);
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var tempIcon = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tempIcon.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private void ExitApplication()
        {
            _deviceWatchTimer.Stop();
            _deviceWatchTimer.Dispose();
            _trayIcon.Visible = false;
            var menu = _trayIcon.ContextMenuStrip;
            _trayIcon.ContextMenuStrip = null;
            if (menu != null) menu.Dispose();
            _trayIcon.Dispose();
            _iconLocked.Dispose();
            _iconPaused.Dispose();
            _monitor.Dispose();
            Application.Exit();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--test")
            {
                using (var monitor = new MicVolumeMonitor())
                {
                    float vol = monitor.GetCurrentVolume();
                    Console.WriteLine("Current Default Mic Volume: " + (vol >= 0 ? ((int)Math.Round(vol * 100)).ToString() + "%" : "No capture device found"));
                }
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\MicVolumeLock_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "Mic Volume Lock sudah berjalan di System Tray (pojok kanan bawah taskbar).\n\n" +
                        "Jika ikon mikrofon hijau belum terlihat:\n" +
                        "1. Klik panah (^) di pojok kanan bawah taskbar, atau\n" +
                        "2. Agar selalu tampil di Windows 11:\n" +
                        "   Windows > Settings > Personalization > Taskbar > Other system tray icons > aktifkan (ON) MicVolumeLock.exe.",
                        "Mic Volume Lock",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }
}
