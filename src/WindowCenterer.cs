using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WindowsCentered
{
    internal enum CenterResult
    {
        Centered,
        Skipped,
        AccessDenied,
        Failed
    }

    /// <summary>
    /// Moves a top-level window to the center of the monitor it is on, keeping its size.
    /// The move is animated unless the user has turned off Windows' "Animation effects".
    /// </summary>
    internal static class WindowCenterer
    {
        private const double AnimationMs = 300;
        private const int AnimationStackBytes = 128 * 1024;

        private const uint MoveFlags =
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER |
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER;

        // Shell surfaces that can hold focus but are not app windows:
        // desktop, taskbars, Start/Search, tray overflow, Task View.
        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow",
            "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland",
            "XamlExplorerHostIslandWindow",
            "MultitaskingViewFrame",
            "ForegroundStaging"
        };

        // The latest animation started for each window. Starting a new one on the same window
        // (pressing the shortcut again mid-move) makes the older one stop.
        private static readonly object AnimationGate = new object();
        private static readonly Dictionary<IntPtr, int> Animations = new Dictionary<IntPtr, int>();
        private static int lastAnimationId;

        /// <summary>
        /// Centers the foreground window. <paramref name="finished"/> is called once the move is done,
        /// on the caller's thread (the move itself animates on a background thread).
        /// </summary>
        public static void CenterForegroundWindow(Action<CenterResult> finished)
        {
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                finished(CenterResult.Skipped);
                return;
            }

            IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
            Center(root != IntPtr.Zero ? root : hwnd, finished);
        }

        public static void Center(IntPtr hwnd, Action<CenterResult> finished)
        {
            if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd) ||
                IsShellWindow(hwnd) || NativeMethods.IsHungAppWindow(hwnd))
            {
                finished(CenterResult.Skipped);
                return;
            }

            // Pick the monitor before restoring, so a maximized window is centered where the user sees it.
            NativeMethods.MONITORINFO monitor = new NativeMethods.MONITORINFO();
            monitor.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            IntPtr hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (!NativeMethods.GetMonitorInfo(hMonitor, ref monitor))
            {
                finished(CenterResult.Failed);
                return;
            }

            Rectangle workArea = ToRectangle(monitor.rcWork);

            if (NativeMethods.IsZoomed(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }
            else if (IsFullScreen(hwnd, ToRectangle(monitor.rcMonitor)))
            {
                finished(CenterResult.Skipped);
                return;
            }

            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(hwnd, out rect))
            {
                finished(CenterResult.Failed);
                return;
            }

            Rectangle window = ToRectangle(rect);
            Point start = window.Location;
            if (CenterMath.CenteredLocation(window, GetVisibleBounds(hwnd, window), workArea) == start)
            {
                finished(CenterResult.Centered);
                return;
            }

            int id = BeginAnimation(hwnd);

            if (!AnimationsEnabled())
            {
                CenterResult result = Animate(hwnd, start, workArea, id, 0);
                finished(result);
                return;
            }

            // A short-lived thread with a small stack: it ends with the animation, unlike thread-pool
            // threads, which linger (and keep their memory) long after the app has gone idle again.
            SynchronizationContext caller = SynchronizationContext.Current;
            Thread animation = new Thread(
                delegate()
                {
                    CenterResult result = Animate(hwnd, start, workArea, id, AnimationMs);
                    if (caller != null)
                    {
                        caller.Post(delegate { finished(result); }, null);
                    }
                    else
                    {
                        finished(result);
                    }
                },
                AnimationStackBytes);
            animation.IsBackground = true;
            animation.Name = "Window animation";
            animation.Start();
        }

        /// <summary>Moves the window from <paramref name="start"/> to the center over <paramref name="durationMs"/>.</summary>
        private static CenterResult Animate(IntPtr hwnd, Point start, Rectangle workArea, int id, double durationMs)
        {
            try
            {
                Stopwatch clock = Stopwatch.StartNew();
                while (IsCurrentAnimation(hwnd, id))
                {
                    double progress = durationMs <= 0 ? 1 : Math.Min(1, clock.Elapsed.TotalMilliseconds / durationMs);
                    CenterResult result = Step(hwnd, start, workArea, progress);
                    if (result != CenterResult.Centered)
                    {
                        return result;
                    }

                    if (progress >= 1)
                    {
                        // Landing on a monitor with a different DPI can make the app resize itself.
                        // Step once more so it ends up centered at its new size (a no-op otherwise).
                        return Step(hwnd, start, workArea, 1);
                    }

                    // Wait for the next frame the compositor draws, so the motion is smooth.
                    if (NativeMethods.DwmFlush() != 0)
                    {
                        Thread.Sleep(10);
                    }
                }

                // A newer request for the same window took over and will finish the move.
                return CenterResult.Skipped;
            }
            finally
            {
                EndAnimation(hwnd, id);
            }
        }

        /// <summary>
        /// Moves the window <paramref name="progress"/> (0 to 1, eased) of the way from
        /// <paramref name="start"/> to the center. The center is recomputed from the window's
        /// current size every step, so a window that resizes itself mid-move still lands centered.
        /// </summary>
        private static CenterResult Step(IntPtr hwnd, Point start, Rectangle workArea, double progress)
        {
            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(hwnd, out rect))
            {
                return CenterResult.Failed;
            }

            Rectangle window = ToRectangle(rect);
            Point target = CenterMath.CenteredLocation(window, GetVisibleBounds(hwnd, window), workArea);
            Point next = CenterMath.Interpolate(start, target, CenterMath.EaseInOut(progress));
            if (next == window.Location)
            {
                return CenterResult.Centered;
            }

            if (!NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, next.X, next.Y, 0, 0, MoveFlags))
            {
                // Windows blocks moving windows of elevated (administrator) apps from a normal process.
                return Marshal.GetLastWin32Error() == NativeMethods.ERROR_ACCESS_DENIED
                    ? CenterResult.AccessDenied
                    : CenterResult.Failed;
            }

            return CenterResult.Centered;
        }

        /// <summary>Follows Settings › Accessibility › Visual effects › Animation effects.</summary>
        private static bool AnimationsEnabled()
        {
            bool enabled;
            return !NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETCLIENTAREAANIMATION, 0, out enabled, 0) || enabled;
        }

        private static int BeginAnimation(IntPtr hwnd)
        {
            lock (AnimationGate)
            {
                int id = ++lastAnimationId;
                Animations[hwnd] = id;
                return id;
            }
        }

        private static bool IsCurrentAnimation(IntPtr hwnd, int id)
        {
            lock (AnimationGate)
            {
                int current;
                return Animations.TryGetValue(hwnd, out current) && current == id;
            }
        }

        private static void EndAnimation(IntPtr hwnd, int id)
        {
            lock (AnimationGate)
            {
                if (IsCurrentAnimation(hwnd, id))
                {
                    Animations.Remove(hwnd);
                }
            }
        }

        private static bool IsShellWindow(IntPtr hwnd)
        {
            StringBuilder className = new StringBuilder(256);
            return NativeMethods.GetClassName(hwnd, className, className.Capacity) > 0 &&
                ShellClasses.Contains(className.ToString());
        }

        private static bool IsFullScreen(IntPtr hwnd, Rectangle monitorBounds)
        {
            NativeMethods.RECT rect;
            return NativeMethods.GetWindowRect(hwnd, out rect) && ToRectangle(rect) == monitorBounds;
        }

        private static Rectangle GetVisibleBounds(IntPtr hwnd, Rectangle fallback)
        {
            NativeMethods.RECT rect;
            int hr = NativeMethods.DwmGetWindowAttribute(
                hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(NativeMethods.RECT)));
            Rectangle bounds = ToRectangle(rect);
            return hr == 0 && bounds.Width > 0 && bounds.Height > 0 ? bounds : fallback;
        }

        private static Rectangle ToRectangle(NativeMethods.RECT r)
        {
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
    }
}
