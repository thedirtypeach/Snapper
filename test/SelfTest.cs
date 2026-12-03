using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace Snapper
{
    // Unit checks for zone geometry, then end-to-end drags of a real window in another process
    // against a running Snapper.exe. The end-to-end part drives the real mouse on the primary monitor.
    static class SelfTest
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

        // Absolute move through the input stream (as a real mouse would), across the virtual desktop.
        static void SetCursorPos(int x, int y)
        {
            int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
            mouse_event(0x0001 | 0x8000 | 0x4000, (x - vx) * 65535 / (vw - 1), (y - vy) * 65535 / (vh - 1), 0, UIntPtr.Zero);
        }
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);

        static int failures;

        static void Check(string name, object expected, object actual)
        {
            bool ok = Equals(expected, actual);
            if (!ok) failures++;
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok ? "" : "  expected " + expected + ", got " + actual));
        }

        static int Main(string[] args)
        {
            Unit();
            if (args.Length > 0 && args[0] == "--e2e") EndToEnd();
            Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
            return failures == 0 ? 0 : 1;
        }

        static void Unit()
        {
            Rectangle m = new Rectangle(0, 0, 5120, 1440);
            Check("left edge middle", Zone.LeftHalf, Zones.Classify(new Point(0, 720), m, 1));
            Check("right edge middle", Zone.RightHalf, Zones.Classify(new Point(5119, 720), m, 1));
            Check("top middle", Zone.Maximize, Zones.Classify(new Point(2560, 0), m, 1));
            Check("top-left corner", Zone.TopLeftSixth, Zones.Classify(new Point(0, 0), m, 1));
            Check("bottom-right corner", Zone.BottomRightSixth, Zones.Classify(new Point(5119, 1439), m, 1));
            Check("left edge below corner", Zone.TopHalf, Zones.Classify(new Point(0, 60), m, 1));
            Check("right edge above corner", Zone.BottomHalf, Zones.Classify(new Point(5119, 1380), m, 1));
            Check("bottom left third", Zone.LeftThird, Zones.Classify(new Point(800, 1439), m, 1));
            Check("bottom center third", Zone.CenterThird, Zones.Classify(new Point(2560, 1439), m, 1));
            Check("bottom right third", Zone.RightThird, Zones.Classify(new Point(4000, 1439), m, 1));
            Check("interior", Zone.None, Zones.Classify(new Point(2560, 720), m, 1));
            Check("margin scales with DPI", Zone.LeftHalf, Zones.Classify(new Point(9, 720), m, 2));

            Check("left half rect", new Rectangle(0, 0, 2560, 1440), Zones.Target(Zone.LeftHalf, m));
            Check("center third rect", new Rectangle(1706, 0, 1707, 1440), Zones.Target(Zone.CenterThird, m));
            Check("last two thirds rect", new Rectangle(1706, 0, 3414, 1440), Zones.Target(Zone.LastTwoThirds, m));
            Check("top-left sixth rect", new Rectangle(0, 0, 1706, 720), Zones.Target(Zone.TopLeftSixth, m));
            Check("bottom-right sixth rect", new Rectangle(3413, 720, 1707, 720), Zones.Target(Zone.BottomRightSixth, m));
            Check("work area offset", new Rectangle(116, 40, 34, 30), Zones.Target(Zone.BottomRightSixth, new Rectangle(50, 10, 100, 60)));

            ZoneTracker t = new ZoneTracker();
            Check("center alone", Zone.CenterThird, t.Next(Zone.CenterThird));
            t.Next(Zone.LeftThird);
            Check("left third then center", Zone.FirstTwoThirds, t.Next(Zone.CenterThird));
            t.Next(Zone.None);
            Check("reset after leaving bottom", Zone.CenterThird, t.Next(Zone.CenterThird));
            t.Next(Zone.RightThird);
            Check("right third then center", Zone.LastTwoThirds, t.Next(Zone.CenterThird));
        }

        static void EndToEnd()
        {
            Process form = Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; " +
                "$f = New-Object Windows.Forms.Form; $f.Text = 'SnapperTest'; $f.TopMost = $true; " +
                "[Windows.Forms.Application]::Run($f)\"") { WindowStyle = ProcessWindowStyle.Hidden });
            try
            {
                IntPtr hwnd = IntPtr.Zero;
                for (int i = 0; i < 100 && hwnd == IntPtr.Zero; i++) { Thread.Sleep(100); hwnd = FindWindow(null, "SnapperTest"); }
                if (hwnd == IntPtr.Zero) { Check("test window appears", true, false); return; }
                Thread.Sleep(1000); // a press before the new window finishes showing is lost

                Rectangle work = Screen().WorkingArea;
                Drag(hwnd, "drag to left edge", new[] { new Point(0, 720) }, Zones.Target(Zone.LeftHalf, work));
                Drag(hwnd, "drag to right edge", new[] { new Point(5119, 720) }, Zones.Target(Zone.RightHalf, work));
                Drag(hwnd, "drag to top-left corner", new[] { new Point(0, 0) }, Zones.Target(Zone.TopLeftSixth, work));
                Drag(hwnd, "drag to left edge below corner", new[] { new Point(0, 60) }, Zones.Target(Zone.TopHalf, work));
                Drag(hwnd, "drag to bottom left third", new[] { new Point(800, 1439) }, Zones.Target(Zone.LeftThird, work));
                Drag(hwnd, "drag to bottom center third", new[] { new Point(2560, 1439) }, Zones.Target(Zone.CenterThird, work));
                Drag(hwnd, "drag bottom left third to center", new[] { new Point(800, 1439), new Point(2560, 1439) },
                    Zones.Target(Zone.FirstTwoThirds, work));
                Drag(hwnd, "drag to interior leaves size", new[] { new Point(2000, 600) }, Rectangle.Empty);
                Resize(hwnd);
                Drag(hwnd, "drag to top maximizes", new[] { new Point(2560, 0) }, Rectangle.Empty);
                Check("drag to top maximizes: zoomed", true, Native.IsZoomed(hwnd));
            }
            finally
            {
                if (!form.HasExited) form.Kill();
            }
        }

        static System.Windows.Forms.Screen Screen() { return System.Windows.Forms.Screen.PrimaryScreen; }

        // Resets the window to 800x500 at (1500,400), drags its caption through the waypoints and
        // releases at the last one. expected empty = only check the size was kept (or skip if maximized).
        static void Drag(IntPtr hwnd, string name, Point[] path, Rectangle expected)
        {
            Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Native.SetWindowPos(hwnd, IntPtr.Zero, 1500, 400, 800, 500, Native.SWP_NOZORDER);
            Thread.Sleep(300);
            RECT start = Frame(hwnd);
            Point cur = new Point(start.Left + 200, start.Top + 15);
            SetCursorPos(cur.X, cur.Y);
            Thread.Sleep(100);
            POINT pt; pt.X = cur.X; pt.Y = cur.Y;
            if (GetAncestor(WindowFromPoint(pt), 2) != hwnd) Console.WriteLine("  note: press point is over another window");
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            foreach (Point to in path)
            {
                for (int i = 1; i <= 30; i++)
                {
                    SetCursorPos(cur.X + (to.X - cur.X) * i / 30, cur.Y + (to.Y - cur.Y) * i / 30);
                    Thread.Sleep(10);
                }
                cur = to;
                Thread.Sleep(150);
            }
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(500);
            RECT f = Frame(hwnd);
            Rectangle got = new Rectangle(f.Left, f.Top, f.Width, f.Height);
            if (expected != Rectangle.Empty) Check(name, expected, got);
            else if (path[path.Length - 1].Y > 0) Check(name, new Size(start.Width, start.Height), got.Size);
        }

        // Drags the right resize border to the right screen edge: a resize, so it must not snap.
        static void Resize(IntPtr hwnd)
        {
            Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Native.SetWindowPos(hwnd, IntPtr.Zero, 1500, 400, 800, 500, Native.SWP_NOZORDER);
            Thread.Sleep(300);
            RECT start = Frame(hwnd);
            int y = start.Top + start.Height / 2;
            SetCursorPos(start.Right + 3, y);
            Thread.Sleep(200);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            for (int i = 1; i <= 30; i++) { SetCursorPos(start.Right + 3 + (5119 - start.Right - 3) * i / 30, y); Thread.Sleep(10); }
            Thread.Sleep(150);
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(500);
            RECT f = Frame(hwnd);
            Check("resize to right edge: left edge kept", start.Left, f.Left);
            Check("resize to right edge: height kept", start.Height, f.Height);
            Check("resize to right edge: widened", true, f.Width > start.Width);
        }

        static RECT Frame(IntPtr hwnd)
        {
            RECT r;
            Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16);
            return r;
        }
    }
}
