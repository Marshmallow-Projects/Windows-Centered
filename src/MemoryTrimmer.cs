using System;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>
    /// Gives memory back to Windows once the app goes idle (a few seconds after startup, after
    /// centering a window, or after a dialog closes). The app spends nearly all its time waiting
    /// for the shortcut, so there is no reason to hold on to memory used by startup or by dialogs.
    /// </summary>
    /// <remarks>
    /// Unused .NET objects are collected first, then the process working set is emptied. Pages the
    /// app needs again (for example, the code that centers a window) are brought back by Windows
    /// on the next use, which takes well under a millisecond for an app this small.
    /// </remarks>
    internal sealed class MemoryTrimmer : IDisposable
    {
        private const int IdleDelayMs = 3000;

        private readonly Timer timer = new Timer { Interval = IdleDelayMs };

        public MemoryTrimmer()
        {
            timer.Tick += delegate
            {
                timer.Stop();
                Trim();
            };
        }

        /// <summary>Trims after <see cref="IdleDelayMs"/> without further activity.</summary>
        public void Schedule()
        {
            timer.Stop();
            timer.Start();
        }

        public void Dispose()
        {
            timer.Dispose();
        }

        private static void Trim()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            NativeMethods.SetProcessWorkingSetSize(NativeMethods.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
        }
    }
}
