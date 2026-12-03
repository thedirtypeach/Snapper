using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Snapper
{
    static class Program
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "Snapper";

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, @"Local\Snapper.SingleInstance", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                using (DragSnapper snapper = new DragSnapper())
                using (Icon icon = MakeIcon())
                using (NotifyIcon tray = new NotifyIcon())
                {
                    tray.Icon = icon;
                    tray.Text = "Snapper";
                    tray.ContextMenuStrip = BuildMenu(snapper);
                    tray.Visible = true;
                    Application.Run();
                    tray.Visible = false;
                }
            }
        }

        static ContextMenuStrip BuildMenu(DragSnapper snapper)
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem snap = new ToolStripMenuItem("Snap on drag") { Checked = true, CheckOnClick = true };
            snap.CheckedChanged += delegate { snapper.Enabled = snap.Checked; };

            ToolStripMenuItem startup = new ToolStripMenuItem("Start with Windows") { Checked = StartsWithWindows(), CheckOnClick = true };
            startup.CheckedChanged += delegate { SetStartsWithWindows(startup.Checked); };

            menu.Items.Add(snap);
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Application.Exit(); });
            return menu;
        }

        static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }

        static bool StartsWithWindows()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && Command.Equals(k.GetValue(RunValue) as string, StringComparison.OrdinalIgnoreCase);
        }

        static void SetStartsWithWindows(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunValue, Command);
                else k.DeleteValue(RunValue, false);
            }
        }

        // A window outline with its left half filled.
        static Icon MakeIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen pen = new Pen(Color.White, 3))
            {
                g.Clear(Color.Transparent);
                g.FillRectangle(Brushes.White, 3, 5, 13, 22);
                g.DrawRectangle(pen, 3, 5, 26, 22);
                IntPtr h = bmp.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }
    }
}
