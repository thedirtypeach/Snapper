using System;
using System.Drawing;
using System.Windows.Forms;

namespace Snapper
{
    // Translucent preview of where the window will land. Click-through and never activated,
    // so it cannot steal the drag. Alpha 0.3 and a 2 px border match Rectangle's footprint defaults.
    sealed class Footprint : Form
    {
        Rectangle shown = Rectangle.Empty;

        public Footprint()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(120, 160, 220);
            Opacity = 0.3;
            ResizeRedraw = true;
            CreateHandle();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOPMOST | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW
                    | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (Pen pen = new Pen(Color.FromArgb(20, 60, 140), 2))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }
        }

        // Positions in physical pixels through Win32, bypassing WinForms DPI scaling.
        public void ShowAt(Rectangle r)
        {
            if (r == shown) return;
            shown = r;
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        public void HideFootprint()
        {
            if (shown == Rectangle.Empty) return;
            shown = Rectangle.Empty;
            Native.ShowWindow(Handle, Native.SW_HIDE);
        }
    }
}
