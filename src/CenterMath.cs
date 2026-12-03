using System;
using System.Drawing;

namespace WindowsCentered
{
    /// <summary>
    /// Pure geometry and easing for centering. Kept free of Win32 calls so it can be unit-tested.
    /// All rectangles are in physical screen pixels.
    /// </summary>
    internal static class CenterMath
    {
        /// <summary>
        /// Ease-in-out cubic: starts gently, speeds up, then settles gently, so the eye can follow
        /// the window the whole way (similar to macOS window animations). Clamps t to [0, 1].
        /// </summary>
        public static double EaseInOut(double t)
        {
            if (t <= 0)
            {
                return 0;
            }

            if (t >= 1)
            {
                return 1;
            }

            if (t < 0.5)
            {
                return 4 * t * t * t;
            }

            double remaining = 2 - 2 * t;
            return 1 - remaining * remaining * remaining / 2;
        }

        /// <summary>The point <paramref name="fraction"/> of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static Point Interpolate(Point from, Point to, double fraction)
        {
            return new Point(
                from.X + (int)Math.Round((to.X - from.X) * fraction),
                from.Y + (int)Math.Round((to.Y - from.Y) * fraction));
        }

        /// <param name="windowBounds">
        /// GetWindowRect result. On Windows 10/11 this includes invisible resize borders
        /// (usually 7px left, right and bottom), so centering it directly looks off-center.
        /// </param>
        /// <param name="visibleBounds">DWM extended frame bounds: the part of the window the user sees.</param>
        /// <param name="workArea">The monitor's work area, which excludes the taskbar.</param>
        /// <returns>
        /// Top-left position to pass to SetWindowPos so the visible frame is centered in the work area.
        /// A window larger than the work area is pinned to the work area's top/left edge instead,
        /// so its title bar and caption buttons stay reachable.
        /// </returns>
        public static Point CenteredLocation(Rectangle windowBounds, Rectangle visibleBounds, Rectangle workArea)
        {
            int x = visibleBounds.Width >= workArea.Width
                ? workArea.Left
                : workArea.Left + (workArea.Width - visibleBounds.Width) / 2;
            int y = visibleBounds.Height >= workArea.Height
                ? workArea.Top
                : workArea.Top + (workArea.Height - visibleBounds.Height) / 2;

            // Translate from the visible frame back to the full window rectangle.
            return new Point(
                x + (windowBounds.Left - visibleBounds.Left),
                y + (windowBounds.Top - visibleBounds.Top));
        }
    }
}
