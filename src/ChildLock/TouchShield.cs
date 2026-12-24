using System.Runtime.InteropServices;
using static ChildLock.Native.NativeMethods;

namespace ChildLock;

/// <summary>
/// Blocks touchscreens and pens while the mouse is locked. Apps read those as pointer input, which the mouse
/// hook never sees, so one invisible window per screen lies on top and swallows it. If ChildLock ever dies,
/// Windows removes the windows with it, so touch always comes back.
/// </summary>
internal sealed class TouchShield : IDisposable
{
    readonly List<ShieldForm> _forms = [];
    bool _shown;

    public void Show()
    {
        if (_shown) return;
        _shown = true;
        CreateForms();
    }

    public void Hide()
    {
        _shown = false;
        DisposeForms();
    }

    /// <summary>Screens were added, removed or rearranged.</summary>
    public void Rebuild()
    {
        if (!_shown) return;
        DisposeForms();
        CreateForms();
    }

    public void EnsureTopmost()
    {
        foreach (var form in _forms) form.EnsureTopmost();
    }

    void CreateForms()
    {
        // A video player may have hidden the pointer. Keep it the way it is now, or it would pop up over the video.
        var cursor = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        nint handle = GetCursorInfo(ref cursor) ? cursor.hCursor : 0;
        foreach (var screen in Screen.AllScreens)
        {
            var form = new ShieldForm(screen, handle);
            _forms.Add(form);
            form.Show();
        }
    }

    void DisposeForms()
    {
        foreach (var form in _forms) form.Dispose();
        _forms.Clear();
    }

    public void Dispose() => Hide();

    sealed class ShieldForm : Form
    {
        readonly Screen _screen;
        readonly nint _cursor;

        public ShieldForm(Screen screen, nint cursor)
        {
            _screen = screen;
            _cursor = cursor;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            // 1 of 255: invisible, but not 0, because input falls through a fully transparent window. Staying
            // translucent also matters to browsers, which stop drawing a video that an opaque window covers.
            Opacity = 0.005;
            Text = "ChildLock touch shield";
            Bounds = screen.Bounds;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }

        public void EnsureTopmost()
        {
            if (IsHandleCreated && Visible)
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            Bounds = _screen.Bounds; // always the whole screen, whatever size Windows suggests
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                // Handled here, so Windows doesn't turn them into mouse clicks or gestures either.
                case WM_POINTERUPDATE or WM_POINTERDOWN or WM_POINTERUP or WM_POINTERWHEEL or WM_POINTERHWHEEL:
                    m.Result = 0;
                    return;
                case WM_POINTERACTIVATE:
                    m.Result = PA_NOACTIVATE;
                    return;
                case WM_MOUSEACTIVATE:
                    m.Result = MA_NOACTIVATEANDEAT;
                    return;
                case WM_SETCURSOR:
                    SetCursor(_cursor);
                    m.Result = 1;
                    return;
            }
            base.WndProc(ref m);
        }
    }
}
