using System.Windows.Threading;
using Microsoft.Win32;

namespace OpenUU.Host;

using OpenUU.Shared;

/// <summary>
/// Driverless Windows privacy screen (Plan A) powered by <c>SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)</c>.
/// Renders a click-through black topmost curtain across all physical monitors so local onlookers see a black screen,
/// while DWM / DXGI capture automatically excludes the curtain and streams the real desktop to the remote controller.
/// Pressing <c>Ctrl + Alt + End</c> on the host immediately disables the curtain.
/// </summary>
public sealed class PrivacyScreenManager : IDisposable
{
    private const int EmergencyHotkeyId = 0x554F; // "OU"

    private readonly List<PrivacyOverlayForm> _overlays = new();
    private DispatcherTimer? _topmostTimer;
    private bool _isActive;
    private bool _disposed;

    public bool IsActive => _isActive;

    public Action<string>? OnStatus;
    public Action? OnEmergencyExit;

    public PrivacyScreenManager()
    {
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void SetActive(bool active)
    {
        if (_disposed) return;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => SetActive(active));
            return;
        }

        if (active == _isActive) return;

        if (active)
            ActivateOnUiThread();
        else
            DeactivateOnUiThread(notifyLog: true);
    }

    private void ActivateOnUiThread()
    {
        if (_disposed || _isActive) return;

        var screens = System.Windows.Forms.Screen.AllScreens;
        if (screens.Length == 0) return;

        var created = new List<PrivacyOverlayForm>(screens.Length);
        bool primaryCreated = false;

        try
        {
            foreach (var screen in screens)
            {
                bool isPrimary = screen.Primary || (!primaryCreated && created.Count == screens.Length - 1);
                if (isPrimary) primaryCreated = true;

                var form = new PrivacyOverlayForm(screen.Bounds, isPrimary, EmergencyHotkeyId);
                if (!form.PrepareAndExcludeFromCapture())
                {
                    form.Dispose();
                    throw new PlatformNotSupportedException("SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) failed");
                }

                if (isPrimary)
                {
                    form.EmergencyExitRequested += HandleEmergencyExit;
                    form.RegisterEmergencyHotkey();
                }

                created.Add(form);
            }

            foreach (var form in created)
            {
                form.ShowWithoutFocusAndPinTop();
                _overlays.Add(form);
            }

            _isActive = true;
            StartTopmostTimer();
            OnStatus?.Invoke(L10n.T("host.privacy_enabled"));
        }
        catch (Exception ex)
        {
            foreach (var form in created)
            {
                try { form.Dispose(); } catch { }
            }
            _overlays.Clear();
            _isActive = false;
            StopTopmostTimer();
            OpenUULogger.Shared.Warn("PrivacyScreen", $"Failed to enable privacy screen: {ex.Message}");
            OnStatus?.Invoke(L10n.T("host.privacy_unsupported"));
        }
    }

    private void DeactivateOnUiThread(bool notifyLog)
    {
        StopTopmostTimer();
        bool wasActive = _isActive || _overlays.Count > 0;
        _isActive = false;

        foreach (var form in _overlays)
        {
            try
            {
                form.EmergencyExitRequested -= HandleEmergencyExit;
                form.UnregisterEmergencyHotkey();
                form.Close();
                form.Dispose();
            }
            catch
            {
            }
        }
        _overlays.Clear();

        if (wasActive && notifyLog)
            OnStatus?.Invoke(L10n.T("host.privacy_disabled"));
    }

    private void HandleEmergencyExit()
    {
        if (_disposed) return;
        DeactivateOnUiThread(notifyLog: false);
        OnStatus?.Invoke(L10n.T("host.privacy_emergency_exit"));
        OnEmergencyExit?.Invoke();
    }

    private void StartTopmostTimer()
    {
        StopTopmostTimer();
        _topmostTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _topmostTimer.Tick += (_, _) =>
        {
            if (!_isActive || _disposed) return;
            foreach (var form in _overlays)
                form.EnsureTopMost();
        };
        _topmostTimer.Start();
    }

    private void StopTopmostTimer()
    {
        if (_topmostTimer != null)
        {
            _topmostTimer.Stop();
            _topmostTimer = null;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (_disposed || !_isActive) return;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        dispatcher.BeginInvoke(() =>
        {
            if (_disposed || !_isActive) return;
            DeactivateOnUiThread(notifyLog: false);
            ActivateOnUiThread();
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            try { dispatcher.Invoke(() => DeactivateOnUiThread(notifyLog: false)); } catch { }
        }
        else
        {
            DeactivateOnUiThread(notifyLog: false);
        }
    }

    private sealed class PrivacyOverlayForm : System.Windows.Forms.Form
    {
        private readonly System.Drawing.Rectangle _targetBounds;
        private readonly bool _showHint;
        private readonly int _hotkeyId;
        private bool _hotkeyRegistered;

        public event Action? EmergencyExitRequested;

        public PrivacyOverlayForm(System.Drawing.Rectangle bounds, bool showHint, int hotkeyId)
        {
            _targetBounds = bounds;
            _showHint = showHint;
            _hotkeyId = hotkeyId;

            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = System.Drawing.Color.Black;
            StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            Bounds = bounds;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation => true;

        protected override System.Windows.Forms.CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= (int)(
                    Win32Interop.WS_EX_TOOLWINDOW |
                    Win32Interop.WS_EX_TOPMOST |
                    Win32Interop.WS_EX_NOACTIVATE |
                    Win32Interop.WS_EX_TRANSPARENT |
                    Win32Interop.WS_EX_LAYERED
                );
                return cp;
            }
        }

        public bool PrepareAndExcludeFromCapture()
        {
            CreateHandle();
            if (!IsHandleCreated) return false;

            Win32Interop.SetLayeredWindowAttributes(Handle, 0, 255, Win32Interop.LWA_ALPHA);
            return Win32Interop.SetWindowDisplayAffinity(Handle, Win32Interop.WDA_EXCLUDEFROMCAPTURE);
        }

        public void RegisterEmergencyHotkey()
        {
            if (!IsHandleCreated || _hotkeyRegistered) return;
            _hotkeyRegistered = Win32Interop.RegisterHotKey(
                Handle,
                _hotkeyId,
                Win32Interop.MOD_CONTROL | Win32Interop.MOD_ALT | Win32Interop.MOD_NOREPEAT,
                Win32Interop.VK_END
            );
        }

        public void UnregisterEmergencyHotkey()
        {
            if (IsHandleCreated && _hotkeyRegistered)
            {
                Win32Interop.UnregisterHotKey(Handle, _hotkeyId);
                _hotkeyRegistered = false;
            }
        }

        public void ShowWithoutFocusAndPinTop()
        {
            if (!IsHandleCreated) return;
            Win32Interop.ShowWindow(Handle, Win32Interop.SW_SHOWNOACTIVATE);
            Win32Interop.SetWindowPos(
                Handle,
                Win32Interop.HWND_TOPMOST,
                _targetBounds.Left,
                _targetBounds.Top,
                _targetBounds.Width,
                _targetBounds.Height,
                Win32Interop.SWP_NOACTIVATE
            );
        }

        public void EnsureTopMost()
        {
            if (!IsHandleCreated || IsDisposed) return;
            Win32Interop.SetWindowPos(
                Handle,
                Win32Interop.HWND_TOPMOST,
                _targetBounds.Left,
                _targetBounds.Top,
                _targetBounds.Width,
                _targetBounds.Height,
                Win32Interop.SWP_NOACTIVATE
            );
        }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!_showHint) return;

            string title = L10n.T("privacy.overlay_title");
            string subtitle = L10n.T("privacy.overlay_hint");

            using var titleFont = new System.Drawing.Font("Microsoft YaHei UI", 18f, System.Drawing.FontStyle.Regular);
            using var subFont = new System.Drawing.Font("Microsoft YaHei UI", 11f, System.Drawing.FontStyle.Regular);
            using var titleBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(140, 140, 140));
            using var subBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(96, 96, 96));
            using var sf = new System.Drawing.StringFormat
            {
                Alignment = System.Drawing.StringAlignment.Center,
                LineAlignment = System.Drawing.StringAlignment.Center
            };

            float cx = ClientSize.Width / 2f;
            float cy = ClientSize.Height / 2f;
            if (string.IsNullOrWhiteSpace(subtitle))
            {
                e.Graphics.DrawString(title, titleFont, titleBrush, cx, cy, sf);
            }
            else
            {
                e.Graphics.DrawString(title, titleFont, titleBrush, cx, cy - 18f, sf);
                e.Graphics.DrawString(subtitle, subFont, subBrush, cx, cy + 18f, sf);
            }
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == Win32Interop.WM_NCHITTEST)
            {
                m.Result = new IntPtr(Win32Interop.HTTRANSPARENT);
                return;
            }
            if (m.Msg == (int)Win32Interop.WM_HOTKEY && m.WParam.ToInt32() == _hotkeyId)
            {
                EmergencyExitRequested?.Invoke();
                return;
            }
            base.WndProc(ref m);
        }
    }
}
