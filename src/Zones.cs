using System.Drawing;

namespace Snapper
{
    enum Zone
    {
        None, Maximize,
        LeftHalf, RightHalf, TopHalf, BottomHalf,
        TopLeftSixth, TopRightSixth, BottomLeftSixth, BottomRightSixth,
        LeftThird, CenterThird, RightThird,
        FirstTwoThirds, LastTwoThirds
    }

    // Snap areas follow Rectangle's README table ("Drag a window to the edge of the screen"), except
    // that corners give sixths rather than quarters, which suits 32:9 monitors (Rectangle offers this
    // as its sixthsSnapArea option): left/right edge -> half, top -> maximize, corners -> sixths, left/right edge just
    // above/below a corner -> top/bottom half, bottom left/center/right -> thirds, and a bottom
    // side third dragged to the bottom center -> first/last two thirds.
    static class Zones
    {
        // In 96-DPI pixels; scaled per monitor. EdgeMargin is Rectangle's snapEdgeMargin default (5).
        // Rectangle's corner and half-band sizes are undocumented; these are our own values.
        public const int EdgeMargin = 5;
        public const int CornerSize = 20;
        public const int HalfBandSize = 120;

        // monitor: full monitor bounds (where the cursor can reach). scale: monitor DPI / 96.
        public static Zone Classify(Point p, Rectangle monitor, double scale)
        {
            int margin = (int)(EdgeMargin * scale);
            int corner = (int)(CornerSize * scale);
            int band = (int)(HalfBandSize * scale);

            bool left = p.X < monitor.Left + margin;
            bool right = p.X >= monitor.Right - margin;
            bool top = p.Y < monitor.Top + margin;
            bool bottom = p.Y >= monitor.Bottom - margin;

            if (left || right)
            {
                int fromTop = p.Y - monitor.Top;
                int fromBottom = monitor.Bottom - 1 - p.Y;
                if (fromTop < corner) return left ? Zone.TopLeftSixth : Zone.TopRightSixth;
                if (fromBottom < corner) return left ? Zone.BottomLeftSixth : Zone.BottomRightSixth;
                if (fromTop < corner + band) return Zone.TopHalf;
                if (fromBottom < corner + band) return Zone.BottomHalf;
                return left ? Zone.LeftHalf : Zone.RightHalf;
            }
            if (top || bottom)
            {
                int fromLeft = p.X - monitor.Left;
                int fromRight = monitor.Right - 1 - p.X;
                if (fromLeft < corner) return top ? Zone.TopLeftSixth : Zone.BottomLeftSixth;
                if (fromRight < corner) return top ? Zone.TopRightSixth : Zone.BottomRightSixth;
                if (top) return Zone.Maximize;
                if (fromLeft * 3 < monitor.Width) return Zone.LeftThird;
                if (fromLeft * 3 < monitor.Width * 2) return Zone.CenterThird;
                return Zone.RightThird;
            }
            return Zone.None;
        }

        // work: the monitor's work area (excludes the taskbar).
        public static Rectangle Target(Zone zone, Rectangle work)
        {
            int x = work.X, y = work.Y, w = work.Width, h = work.Height;
            int w2 = w / 2, h2 = h / 2, t1 = w / 3, t2 = w * 2 / 3;
            switch (zone)
            {
                case Zone.Maximize: return work;
                case Zone.LeftHalf: return new Rectangle(x, y, w2, h);
                case Zone.RightHalf: return new Rectangle(x + w2, y, w - w2, h);
                case Zone.TopHalf: return new Rectangle(x, y, w, h2);
                case Zone.BottomHalf: return new Rectangle(x, y + h2, w, h - h2);
                case Zone.TopLeftSixth: return new Rectangle(x, y, t1, h2);
                case Zone.TopRightSixth: return new Rectangle(x + t2, y, w - t2, h2);
                case Zone.BottomLeftSixth: return new Rectangle(x, y + h2, t1, h - h2);
                case Zone.BottomRightSixth: return new Rectangle(x + t2, y + h2, w - t2, h - h2);
                case Zone.LeftThird: return new Rectangle(x, y, t1, h);
                case Zone.CenterThird: return new Rectangle(x + t1, y, t2 - t1, h);
                case Zone.RightThird: return new Rectangle(x + t2, y, w - t2, h);
                case Zone.FirstTwoThirds: return new Rectangle(x, y, t2, h);
                case Zone.LastTwoThirds: return new Rectangle(x + t1, y, w - t1, h);
                default: return Rectangle.Empty;
            }
        }
    }

    // Turns the raw zone stream of one drag into the zone to apply: entering the bottom
    // center from a bottom side third means two thirds, until the cursor leaves the bottom thirds.
    class ZoneTracker
    {
        Zone sideThird = Zone.None;

        public void Reset() { sideThird = Zone.None; }

        public Zone Next(Zone raw)
        {
            switch (raw)
            {
                case Zone.LeftThird:
                case Zone.RightThird:
                    sideThird = raw;
                    return raw;
                case Zone.CenterThird:
                    if (sideThird == Zone.LeftThird) return Zone.FirstTwoThirds;
                    if (sideThird == Zone.RightThird) return Zone.LastTwoThirds;
                    return raw;
                default:
                    sideThird = Zone.None;
                    return raw;
            }
        }
    }
}
