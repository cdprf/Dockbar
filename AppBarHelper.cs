using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PackageDockBar;

public static class AppBarHelper
{
    private const int ABM_NEW = 0x00000000;
    private const int ABM_REMOVE = 0x00000001;
    private const int ABM_QUERYPOS = 0x00000002;
    private const int ABM_SETPOS = 0x00000003;
    private const int ABM_ACTIVATE = 0x00000006;
    private const int ABM_WINDOWPOSCHANGED = 0x00000009;

    private const int ABE_LEFT = 0;
    private const int ABE_TOP = 1;
    private const int ABE_RIGHT = 2;
    private const int ABE_BOTTOM = 3;

    private const int WM_ACTIVATE = 0x0006;
    private const int WM_WINDOWPOSCHANGED = 0x0047;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uCallbackMessage;
        public int uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [DllImport("shell32.dll", CallingConvention = CallingConvention.StdCall)]
    private static extern uint SHAppBarMessage(int dwMessage, ref APPBARDATA pData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int RegisterWindowMessage(string msg);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyBackdrop(Window window, string themeMode)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        try
        {
            int dark = themeMode.Equals("Light", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, sizeof(int));

            // DWMWA_SYSTEMBACKDROP_TYPE (38): 1=None, 2=Mica, 3=Acrylic, 4=Tabbed (Win11 22H2+)
            int backdrop = themeMode.Equals("Acrylic", StringComparison.OrdinalIgnoreCase) ? 3 : 1;
            DwmSetWindowAttribute(hwnd, 38, ref backdrop, sizeof(int));
        }
        catch { }
    }

    public sealed class AppBarRegistration : IDisposable
    {
        private readonly Window _window;
        private HwndSource? _hwndSource;
        private IntPtr _hwnd;
        private int _callbackMsgId;
        private bool _isRegistered;
        private DockEdge _edge = DockEdge.Top;
        private int _barThicknessDip = 48;
        private bool _reserveSpace = true;

        public AppBarRegistration(Window window)
        {
            _window = window;
        }

        public void Attach()
        {
            _hwnd = new WindowInteropHelper(_window).Handle;
            if (_hwnd == IntPtr.Zero) return;

            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(WndProc);
            _callbackMsgId = RegisterWindowMessage("PackageDockBar_AppBarCallback_" + _hwnd.ToInt64());
        }

        public void Apply(DockEdge edge, int thicknessDip, bool stickReserveSpace, bool autoHide)
        {
            _edge = edge;
            _barThicknessDip = thicknessDip;
            _reserveSpace = stickReserveSpace && !autoHide && edge != DockEdge.Floating;

            if (_hwnd == IntPtr.Zero)
                Attach();

            if (_edge == DockEdge.Floating || !_reserveSpace)
            {
                UnregisterAppBar();
                if (_edge != DockEdge.Floating)
                    PositionWithoutReserving(_edge, thicknessDip);
                return;
            }

            RegisterAppBar();
            SetAppBarPosition(_edge, thicknessDip);
        }

        private void RegisterAppBar()
        {
            if (_isRegistered || _hwnd == IntPtr.Zero) return;
            var abd = new APPBARDATA
            {
                cbSize = Marshal.SizeOf<APPBARDATA>(),
                hWnd = _hwnd,
                uCallbackMessage = _callbackMsgId
            };
            SHAppBarMessage(ABM_NEW, ref abd);
            _isRegistered = true;
        }

        private void UnregisterAppBar()
        {
            if (!_isRegistered || _hwnd == IntPtr.Zero) return;
            var abd = new APPBARDATA
            {
                cbSize = Marshal.SizeOf<APPBARDATA>(),
                hWnd = _hwnd
            };
            SHAppBarMessage(ABM_REMOVE, ref abd);
            _isRegistered = false;
        }

        private void PositionWithoutReserving(DockEdge edge, int thicknessDip)
        {
            var screen = GetCurrentScreen();
            var dpi = VisualTreeHelper.GetDpi(_window);
            var wa = screen.WorkingArea;

            double leftPx = wa.Left, topPx = wa.Top, widthPx = wa.Width, heightPx = wa.Height;
            int thickPx = (int)Math.Round(thicknessDip * dpi.DpiScaleX);

            switch (edge)
            {
                case DockEdge.Top:
                    heightPx = thickPx;
                    break;
                case DockEdge.Bottom:
                    topPx = wa.Bottom - thickPx;
                    heightPx = thickPx;
                    break;
                case DockEdge.Left:
                    widthPx = thickPx;
                    break;
                case DockEdge.Right:
                    leftPx = wa.Right - thickPx;
                    widthPx = thickPx;
                    break;
            }

            _window.Left = leftPx / dpi.DpiScaleX;
            _window.Top = topPx / dpi.DpiScaleY;
            _window.Width = widthPx / dpi.DpiScaleX;
            _window.Height = heightPx / dpi.DpiScaleY;
        }

        private void SetAppBarPosition(DockEdge edge, int thicknessDip)
        {
            if (_hwnd == IntPtr.Zero) return;
            var screen = GetCurrentScreen();
            var dpi = VisualTreeHelper.GetDpi(_window);
            var bounds = screen.Bounds;

            int abEdge = edge switch
            {
                DockEdge.Left => ABE_LEFT,
                DockEdge.Right => ABE_RIGHT,
                DockEdge.Bottom => ABE_BOTTOM,
                _ => ABE_TOP
            };

            int thickPxX = (int)Math.Round(thicknessDip * dpi.DpiScaleX);
            int thickPxY = (int)Math.Round(thicknessDip * dpi.DpiScaleY);

            var abd = new APPBARDATA
            {
                cbSize = Marshal.SizeOf<APPBARDATA>(),
                hWnd = _hwnd,
                uEdge = abEdge,
                rc = new RECT
                {
                    left = bounds.Left,
                    top = bounds.Top,
                    right = bounds.Right,
                    bottom = bounds.Bottom
                }
            };

            SHAppBarMessage(ABM_QUERYPOS, ref abd);

            switch (abEdge)
            {
                case ABE_LEFT:
                    abd.rc.right = abd.rc.left + thickPxX;
                    break;
                case ABE_RIGHT:
                    abd.rc.left = abd.rc.right - thickPxX;
                    break;
                case ABE_TOP:
                    abd.rc.bottom = abd.rc.top + thickPxY;
                    break;
                case ABE_BOTTOM:
                    abd.rc.top = abd.rc.bottom - thickPxY;
                    break;
            }

            SHAppBarMessage(ABM_SETPOS, ref abd);

            _window.Left = abd.rc.left / dpi.DpiScaleX;
            _window.Top = abd.rc.top / dpi.DpiScaleY;
            _window.Width = Math.Max(40, (abd.rc.right - abd.rc.left) / dpi.DpiScaleX);
            _window.Height = Math.Max(40, (abd.rc.bottom - abd.rc.top) / dpi.DpiScaleY);
        }

        private System.Windows.Forms.Screen GetCurrentScreen()
        {
            if (_hwnd != IntPtr.Zero)
                return System.Windows.Forms.Screen.FromHandle(_hwnd);
            return System.Windows.Forms.Screen.PrimaryScreen ?? System.Windows.Forms.Screen.AllScreens[0];
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_isRegistered && msg == _callbackMsgId)
            {
                // ABN_POSCHANGED (1)
                if (wParam.ToInt32() == 1)
                {
                    SetAppBarPosition(_edge, _barThicknessDip);
                }
            }
            else if (_isRegistered && msg == WM_ACTIVATE)
            {
                var abd = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };
                SHAppBarMessage(ABM_ACTIVATE, ref abd);
            }
            else if (_isRegistered && msg == WM_WINDOWPOSCHANGED)
            {
                var abd = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };
                SHAppBarMessage(ABM_WINDOWPOSCHANGED, ref abd);
            }

            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAppBar();
            _hwndSource?.RemoveHook(WndProc);
        }
    }
}
