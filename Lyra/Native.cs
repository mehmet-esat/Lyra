using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Lyra
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_LAYERED = 0x80000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);

        public const uint ES_CONTINUOUS = 0x80000000, ES_DISPLAY_REQUIRED = 0x2, ES_SYSTEM_REQUIRED = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();

        public static void AddExStyle(Window w, int style)
        {
            var h = Handle(w);
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | style);
        }

        public static void RemoveExStyle(Window w, int style)
        {
            var h = Handle(w);
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~style);
        }

        public static void BringTopmost(Window w)
        {
            try { SetWindowPos(Handle(w), HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); } catch { }
        }

        public static void SendToBottom(Window w)
        {
            try { SetWindowPos(Handle(w), HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); } catch { }
        }

        /// <summary>Ön plandaki pencere bir monitörü tamamen kaplıyor mu? (oyun, video, sunum)</summary>
        public static bool IsForegroundFullscreen()
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == GetShellWindow()) return false;
            var sb = new StringBuilder(256);
            GetClassName(fg, sb, sb.Capacity);
            var cls = sb.ToString();
            if (cls == "WorkerW" || cls == "Progman" || cls == "Shell_TrayWnd") return false;
            if (!GetWindowRect(fg, out var r)) return false;
            var mon = MonitorFromWindow(fg, 2);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref mi)) return false;
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                   r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        }

        [DllImport("Shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        /// <summary>Monitörün ölçek oranı (100% = 1.0, 150% = 1.5).</summary>
        public static double MonitorScale(System.Drawing.Rectangle bounds)
        {
            try
            {
                var mon = MonitorFromPoint(new POINT { X = bounds.Left + bounds.Width / 2, Y = bounds.Top + bounds.Height / 2 }, 2);
                if (GetDpiForMonitor(mon, 0, out var dx, out _) == 0 && dx > 0) return dx / 96.0;
            }
            catch { }
            return 1.0;
        }

        /// <summary>Pencereyi piksel koordinatlarıyla yerleştirir. Önce monitöre taşır (DPI değişimi olsun), sonra boyutlar.</summary>
        public static void PlaceWindow(Window w, int x, int y, int cx, int cy)
        {
            var h = Handle(w);
            SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOZORDER);
            SetWindowPos(h, IntPtr.Zero, x, y, cx, cy, SWP_NOACTIVATE | SWP_NOZORDER);
        }

        public const uint SWP_NOZORDER = 0x4;

        /// <summary>Ön planda tam ekran pencere varsa bulunduğu monitörün sınırlarını verir.</summary>
        public static System.Drawing.Rectangle? FullscreenMonitorBounds()
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == GetShellWindow()) return null;
            var sb = new StringBuilder(256);
            GetClassName(fg, sb, sb.Capacity);
            var cls = sb.ToString();
            if (cls == "WorkerW" || cls == "Progman" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return null;
            if (!GetWindowRect(fg, out var r)) return null;
            var mon = MonitorFromWindow(fg, 2);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref mi)) return null;
            var m = mi.rcMonitor;
            if (r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom)
                return new System.Drawing.Rectangle(m.Left, m.Top, m.Right - m.Left, m.Bottom - m.Top);
            return null;
        }

        /// <summary>Normal bir pencereyi verilen monitörün çalışma alanında ortalar.</summary>
        public static void CenterOnScreen(Window w, System.Windows.Forms.Screen sc)
        {
            var h = Handle(w);
            var wa = sc.WorkingArea;
            // önce monitöre taşı (DPI'a göre yeniden boyutlansın), sonra gerçek boyutla ortala
            SetWindowPos(h, IntPtr.Zero, wa.Left + 40, wa.Top + 40, 0, 0, SWP_NOSIZE | SWP_NOZORDER);
            if (!GetWindowRect(h, out var r)) return;
            int ww = r.Right - r.Left, hh = r.Bottom - r.Top;
            SetWindowPos(h, IntPtr.Zero, wa.Left + Math.Max(0, (wa.Width - ww) / 2), wa.Top + Math.Max(0, (wa.Height - hh) / 2), 0, 0, SWP_NOSIZE | SWP_NOZORDER);
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

        /// <summary>
        /// Her monitörde, ekranın ortasındaki en üstteki pencereye bakar; o pencere monitörü tamamen
        /// kaplıyorsa (oyun, tam ekran video) o monitörü listeye ekler. Ön planda olmasına gerek yok,
        /// yani başka monitörde bir şeye tıklasan da alttaki oyun algılanır.
        /// </summary>
        public static System.Collections.Generic.List<System.Drawing.Rectangle> FullscreenMonitors()
        {
            var result = new System.Collections.Generic.List<System.Drawing.Rectangle>();
            var screens = System.Windows.Forms.Screen.AllScreens;
            var done = new bool[screens.Length];
            int remaining = screens.Length;
            uint myPid = (uint)Environment.ProcessId;
            var sb = new StringBuilder(256);
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                GetWindowThreadProcessId(h, out var pid);
                if (pid == myPid) return true;
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                if ((ex & WS_EX_TOOLWINDOW) != 0 || (ex & WS_EX_TRANSPARENT) != 0) return true; // overlay'ler
                if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
                if (!GetWindowRect(h, out var r)) return true;
                if (r.Right - r.Left < 50 || r.Bottom - r.Top < 50) return true;
                sb.Clear();
                GetClassName(h, sb, sb.Capacity);
                var cls = sb.ToString();
                bool shell = cls == "WorkerW" || cls == "Progman";
                if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
                for (int i = 0; i < screens.Length; i++)
                {
                    if (done[i]) continue;
                    var b = screens[i].Bounds;
                    int cx = b.Left + b.Width / 2, cy = b.Top + b.Height / 2;
                    if (cx < r.Left || cx >= r.Right || cy < r.Top || cy >= r.Bottom) continue;
                    // Bu, monitörün ortasındaki en üst pencere
                    done[i] = true; remaining--;
                    if (!shell && r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom)
                        result.Add(b);
                }
                return remaining > 0;
            }, IntPtr.Zero);
            return result;
        }
    }
}
