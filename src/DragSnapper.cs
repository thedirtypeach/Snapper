using System;
using System.Drawing;
using System.Windows.Forms;

namespace Snapper
{
    // Starts on the system move loop of another process's window and follows the drag until the
    // mouse button is released, previewing the snap area under the cursor and applying it on release.
    // The release, not EVENT_SYSTEM_MOVESIZEEND, marks the drop: on Windows 11 an upward drag ends
    // the system loop at once (tested on 26200) while the window keeps following the cursor.
    sealed class DragSnapper : IDisposable
    {
        readonly WinEventProc proc; // held so the GC keeps the native callback alive
        readonly IntPtr hook;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Footprint footprint = new Footprint();
        readonly ZoneTracker tracker = new ZoneTracker();

        IntPtr dragged = IntPtr.Zero;
        Zone zone = Zone.None;
        Rectangle work;
        bool cancelled;
        bool enabled;
        readonly int windowsDocking;

        // Windows' own drag-to-edge docking would race Snapper on every edge drop, so it is off
        // while Snapper is enabled. The change is not written to the user profile (no
        // SPIF_UPDATEINIFILE): if Snapper dies, signing out restores it. Win+Arrow is unaffected.
        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                // The value goes in uiParam: tested on Windows 11 26200, pvParam is ignored.
                uint docking = value ? 0u : (uint)windowsDocking;
                Native.SystemParametersInfoSet(Native.SPI_SETDOCKMOVING, docking, IntPtr.Zero, Native.SPIF_SENDCHANGE);
            }
        }

        public DragSnapper()
        {
            if (!Native.SystemParametersInfoGet(Native.SPI_GETDOCKMOVING, 0, out windowsDocking, 0)) windowsDocking = 1;
            Enabled = true;
            proc = OnWinEvent;
            hook = Native.SetWinEventHook(Native.EVENT_SYSTEM_MOVESIZESTART, Native.EVENT_SYSTEM_MOVESIZESTART,
                IntPtr.Zero, proc, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            if (hook == IntPtr.Zero) throw new InvalidOperationException("SetWinEventHook failed");
            timer.Tick += delegate { Track(); };
        }

        void OnWinEvent(IntPtr h, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != Native.OBJID_WINDOW || idChild != 0) return;
            Begin(hwnd);
        }

        void Begin(IntPtr hwnd)
        {
            if (!Enabled || !PrimaryButtonDown() || IsResize() || !IsResizable(hwnd)) return;
            dragged = hwnd;
            zone = Zone.None;
            cancelled = false;
            tracker.Reset();
            timer.Start();
        }

        void Track()
        {
            if (!PrimaryButtonDown()) { End(); return; }
            if ((Native.GetAsyncKeyState(Native.VK_ESCAPE) & 0x8000) != 0) cancelled = true;
            POINT p;
            Native.GetCursorPos(out p);
            Rectangle monitor;
            double scale;
            MonitorAt(p, out monitor, out work, out scale);
            zone = cancelled ? Zone.None : tracker.Next(Zones.Classify(new Point(p.X, p.Y), monitor, scale));
            if (zone == Zone.None) footprint.HideFootprint();
            else footprint.ShowAt(Zones.Target(zone, work));
        }

        void End()
        {
            timer.Stop();
            footprint.HideFootprint();
            IntPtr hwnd = dragged;
            Zone z = zone;
            Rectangle w = work;
            dragged = IntPtr.Zero;
            if (z == Zone.None) return;
            Apply(hwnd, z, w);
        }

        static void Apply(IntPtr hwnd, Zone z, Rectangle work)
        {
            if (z == Zone.Maximize)
            {
                Native.ShowWindow(hwnd, Native.SW_MAXIMIZE);
                return;
            }
            if (Native.IsZoomed(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Rectangle target = Zones.Target(z, work);
            // Windows 10/11 frames have invisible resize borders: GetWindowRect includes them,
            // the DWM extended frame bounds do not. Size the window so its visible frame fills the
            // target. A second pass corrects for borders that change with DPI after a monitor move.
            for (int pass = 0; pass < 2; pass++)
            {
                RECT outer, visible;
                Native.GetWindowRect(hwnd, out outer);
                if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out visible, 16) != 0)
                    visible = outer;
                int l = visible.Left - outer.Left, t = visible.Top - outer.Top;
                int r = outer.Right - visible.Right, b = outer.Bottom - visible.Bottom;
                if (pass > 0 && visible.Left == target.Left && visible.Top == target.Top
                    && visible.Width == target.Width && visible.Height == target.Height) break;
                Native.SetWindowPos(hwnd, IntPtr.Zero, target.X - l, target.Y - t,
                    target.Width + l + r, target.Height + t + b,
                    Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            }
        }

        static void MonitorAt(POINT p, out Rectangle monitor, out Rectangle work, out double scale)
        {
            IntPtr hmon = Native.MonitorFromPoint(p, Native.MONITOR_DEFAULTTONEAREST);
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO));
            Native.GetMonitorInfo(hmon, ref mi);
            monitor = ToRectangle(mi.rcMonitor);
            work = ToRectangle(mi.rcWork);
            uint dx, dy;
            scale = Native.GetDpiForMonitor(hmon, Native.MDT_EFFECTIVE_DPI, out dx, out dy) == 0 ? dx / 96.0 : 1.0;
        }

        static Rectangle ToRectangle(RECT r) { return new Rectangle(r.Left, r.Top, r.Width, r.Height); }

        // GetAsyncKeyState reads physical buttons, so follow the user's button swap.
        static bool PrimaryButtonDown()
        {
            int vk = Native.GetSystemMetrics(Native.SM_SWAPBUTTON) != 0 ? Native.VK_RBUTTON : Native.VK_LBUTTON;
            return (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        static bool IsResizable(IntPtr hwnd)
        {
            return (Native.GetWindowLong(hwnd, Native.GWL_STYLE) & Native.WS_THICKFRAME) != 0;
        }

        // A resize loop starts with the sizing cursor the system showed over the border. Hit-testing
        // the cursor position instead misfires: a fast upward drag is already over the top border
        // when the loop starts.
        static bool IsResize()
        {
            CURSORINFO ci = new CURSORINFO();
            ci.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(CURSORINFO));
            if (!Native.GetCursorInfo(ref ci)) return false;
            foreach (int id in new[] { Native.IDC_SIZENWSE, Native.IDC_SIZENESW, Native.IDC_SIZEWE, Native.IDC_SIZENS })
                if (ci.hCursor == Native.LoadCursor(IntPtr.Zero, new IntPtr(id))) return true;
            return false;
        }

        public void Dispose()
        {
            Enabled = false;
            timer.Dispose();
            Native.UnhookWinEvent(hook);
            footprint.Dispose();
        }
    }
}
