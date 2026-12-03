using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Snapper
{
    // Scripted demo for docs/demo.gif: covers the primary monitor with a plain backdrop, opens four
    // labeled windows and drags them into an ultrawide layout with the real mouse. Needs a running
    // Snapper; written for the 5120x1440 primary monitor the GIF was recorded on.
    //
    // Handshake with record-demo.ps1 through named events, so the recording holds only the backdrop
    // and never the real desktop: Demo sets Ready once the backdrop is up and waits for Recording;
    // after the last drag it sets Done and waits for Stopped before closing. If the mouse is moved
    // by hand mid-demo, Demo releases the button and exits with code 2.
    static class Demo
    {
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

        static EventWaitHandle Signal(string name)
        {
            return new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\SnapperDemo." + name);
        }

        sealed class Interrupted : Exception { }
        static Point last = new Point(int.MinValue, 0);

        [STAThread]
        static void Main()
        {
            Rectangle screen = Screen.PrimaryScreen.Bounds;
            Form backdrop = new Form
            {
                FormBorderStyle = FormBorderStyle.None, // not resizable, so Snapper leaves it alone
                StartPosition = FormStartPosition.Manual,
                Bounds = screen,
                BackColor = Color.FromArgb(30, 32, 40),
                ShowInTaskbar = false
            };
            Form editor = Window("Editor", Color.FromArgb(198, 219, 239), 900, 260);
            Form chat = Window("Chat", Color.FromArgb(253, 208, 162), 1700, 420);
            Form terminal = Window("Terminal", Color.FromArgb(199, 233, 192), 2600, 300);
            Form browser = Window("Browser", Color.FromArgb(218, 218, 235), 3300, 520);

            backdrop.Shown += delegate
            {
                foreach (Form f in new[] { editor, chat, terminal, browser }) f.Show(backdrop);
                IntPtr e = editor.Handle, c = chat.Handle, t = terminal.Handle, b = browser.Handle;
                new Thread(delegate ()
                {
                    Thread.Sleep(500);
                    Signal("Ready").Set();
                    Signal("Recording").WaitOne();
                    Thread.Sleep(1000);
                    try
                    {
                        int bottom = screen.Bottom - 1, right = screen.Right - 1;
                        // Bottom left third, then along to the center: first two thirds.
                        Drag(e, new Point(800, bottom), new Point(2560, bottom));
                        Drag(t, new Point(right, 0));
                        Drag(b, new Point(right, bottom));
                        Drag(c, new Point(2560, bottom));
                    }
                    catch (Interrupted)
                    {
                        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
                        Environment.Exit(2);
                    }
                    Thread.Sleep(2000);
                    Signal("Done").Set();
                    Signal("Stopped").WaitOne();
                    backdrop.BeginInvoke((MethodInvoker)backdrop.Close);
                }) { IsBackground = true }.Start();
            };
            Application.Run(backdrop);
        }

        static Form Window(string title, Color color, int x, int y)
        {
            Form f = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                BackColor = color
            };
            f.Controls.Add(new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 40, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 50)
            });
            f.Load += delegate { Native.SetWindowPos(f.Handle, IntPtr.Zero, x, y, 1000, 620, Native.SWP_NOZORDER); };
            return f;
        }

        // Grabs the window's title bar and drags it through the waypoints at a human pace,
        // pausing at each so the footprint is visible, then releases.
        static void Drag(IntPtr window, params Point[] path)
        {
            // Raise it first: an earlier snap may cover its title bar. 0x13 = SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE.
            Native.SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, 0x13);
            RECT frame;
            Native.DwmGetWindowAttribute(window, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out frame, 16);
            Point cur = new Point(frame.Left + 150, frame.Top + 15);
            MoveTo(cur);
            Thread.Sleep(400);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            foreach (Point to in path)
            {
                const int steps = 45;
                for (int i = 1; i <= steps; i++)
                {
                    double t = (double)i / steps, k = t * t * (3 - 2 * t); // smoothstep easing
                    MoveTo(new Point(cur.X + (int)((to.X - cur.X) * k), cur.Y + (int)((to.Y - cur.Y) * k)));
                    Thread.Sleep(16);
                }
                cur = to;
                Thread.Sleep(900);
            }
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(800);
        }

        // Absolute move through the input stream, as a real mouse would, across the virtual desktop.
        // Throws Interrupted if the cursor is not where the previous move left it.
        static void MoveTo(Point p)
        {
            POINT now;
            GetCursorPos(out now);
            if (last.X != int.MinValue && (Math.Abs(now.X - last.X) > 3 || Math.Abs(now.Y - last.Y) > 3))
                throw new Interrupted();
            last = p;
            int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
            mouse_event(0x0001 | 0x8000 | 0x4000, (p.X - vx) * 65535 / (vw - 1), (p.Y - vy) * 65535 / (vh - 1), 0, UIntPtr.Zero);
        }
    }
}
