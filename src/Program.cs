using System;
using System.Threading;
using System.Windows.Forms;

namespace WindowsCentered
{
    internal static class Program
    {
        private const string MutexName = @"Local\MarshmallowProjects.WindowsCentered";

        [STAThread]
        private static void Main(string[] args)
        {
            bool launchedAtStartup = false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, Startup.LaunchArgument, StringComparison.OrdinalIgnoreCase))
                {
                    launchedAtStartup = true;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Mutex mutex = TryClaimSingleInstance();
            if (mutex == null)
            {
                if (!launchedAtStartup)
                {
                    MessageBox.Show(
                        "Windows-Centered is already running.\n\n" +
                        "Look for its icon in the notification area next to the clock. " +
                        "You may need to click the ^ arrow to see it.",
                        "Windows-Centered",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                return;
            }

            using (mutex)
            {
                Application.Run(new TrayApp(launchedAtStartup));
            }
        }

        /// <summary>Returns the instance mutex, or null if another copy is already running.</summary>
        private static Mutex TryClaimSingleInstance()
        {
            try
            {
                bool createdNew;
                Mutex mutex = new Mutex(false, MutexName, out createdNew);
                if (createdNew)
                {
                    return mutex;
                }

                mutex.Dispose();
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                // A copy running as administrator owns the mutex and a normal process may not open it.
                return null;
            }
        }
    }
}
