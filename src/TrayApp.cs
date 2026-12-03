using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>The app itself: the notification-area icon, its menu, and the global shortcut.</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private const string AppName = "Windows-Centered";
        private const int BalloonTimeoutMs = 5000;

        private readonly Settings settings = Settings.Load();
        private readonly HotkeyWindow hotkeyWindow = new HotkeyWindow();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly MemoryTrimmer trimmer = new MemoryTrimmer();

        // A native Windows menu: lighter than WinForms' ContextMenuStrip and it looks like
        // every other Windows menu (rounded corners on Windows 11, correct scaling).
        private readonly MenuItem shortcutLabel = new MenuItem { Enabled = false };
        private readonly MenuItem pauseItem = new MenuItem("Pause");
        private readonly MenuItem startupItem = new MenuItem("Run at startup");
        private readonly MenuItem welcomeItem = new MenuItem("Show welcome message");

        private ShortcutForm shortcutForm;
        private FeedbackForm feedbackForm;
        private bool paused;
        private bool warnedAboutElevated;

        public TrayApp(bool launchedAtStartup)
        {
            // Results of the background window animation are posted back to this (UI) thread.
            if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            }

            pauseItem.Click += delegate { SetPaused(!paused); };
            startupItem.Click += delegate { ToggleStartup(); };
            welcomeItem.Click += delegate { ToggleWelcome(); };

            ContextMenu menu = new ContextMenu();
            menu.MenuItems.AddRange(new[]
            {
                shortcutLabel,
                new MenuItem("-"),
                pauseItem,
                new MenuItem("Change shortcut…", delegate { ShowShortcutForm(); }),
                startupItem,
                welcomeItem,
                new MenuItem("-")
            });

            // Only offered once a feedback relay is deployed and its address is set in FeedbackClient.
            if (FeedbackClient.IsConfigured)
            {
                menu.MenuItems.Add(new MenuItem("Suggest a feature…", delegate { ShowFeedbackForm(); }));
                menu.MenuItems.Add(new MenuItem("-"));
            }

            menu.MenuItems.Add(new MenuItem("Exit", delegate { ExitThread(); }));
            menu.Popup += delegate { startupItem.Checked = Startup.IsEnabled; };

            tray.Icon = LoadIcon(SystemInformation.SmallIconSize);
            tray.ContextMenu = menu;
            tray.MouseDoubleClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowShortcutForm();
                }
            };
            tray.Visible = true;

            hotkeyWindow.Pressed += delegate { WindowCenterer.CenterForegroundWindow(OnCenterFinished); };
            bool registered = SyncRegistration();
            UpdateUi();

            if (settings.IsFirstRun)
            {
                // Running the exe once is the whole setup: from now on it starts with Windows.
                // Saving the settings file marks setup as done, so turning startup off later sticks.
                TryRun(delegate { Startup.SetEnabled(true); });
                TryRun(settings.Save);
            }
            else
            {
                TryRun(Startup.UpdatePathIfMoved);
            }

            string howTo = "Press " + settings.Hotkey + " to center the active window.";
            if (!registered)
            {
                ShowShortcutUnavailable();
            }
            else if (settings.IsFirstRun && Startup.IsEnabled)
            {
                ShowBalloon(
                    AppName + " is ready",
                    howTo + " It starts automatically when you sign in. Right-click this icon for options.",
                    ToolTipIcon.Info);
            }
            else if (!launchedAtStartup && settings.ShowWelcome)
            {
                ShowBalloon(AppName + " is running", howTo, ToolTipIcon.Info);
            }

            // Startup work (loading settings, Task Scheduler, the icon) is done; give that memory back.
            trimmer.Schedule();
        }

        internal static Icon LoadIcon(Size size)
        {
            using (Stream stream = typeof(TrayApp).Assembly.GetManifestResourceStream("WindowsCentered.icon.ico"))
            {
                return stream == null ? (Icon)SystemIcons.Application.Clone() : new Icon(stream, size);
            }
        }

        protected override void ExitThreadCore()
        {
            if (shortcutForm != null)
            {
                shortcutForm.Close();
            }

            if (feedbackForm != null)
            {
                feedbackForm.Close();
            }

            hotkeyWindow.Dispose();
            trimmer.Dispose();
            tray.Visible = false;
            tray.Icon.Dispose();
            tray.Dispose();
            base.ExitThreadCore();
        }

        private void OnCenterFinished(CenterResult result)
        {
            trimmer.Schedule();

            if (result == CenterResult.AccessDenied && !warnedAboutElevated)
            {
                warnedAboutElevated = true;
                ShowBalloon(
                    "Can't move that window",
                    "Windows didn't allow it: that app runs with higher permissions than " + AppName + ".",
                    ToolTipIcon.Info);
            }
        }

        /// <summary>
        /// Registers the shortcut when it should be active, unregisters it otherwise
        /// (while paused, or while the shortcut dialog is recording keys).
        /// Returns false if registration was needed and failed.
        /// </summary>
        private bool SyncRegistration()
        {
            if (paused || shortcutForm != null)
            {
                hotkeyWindow.Unregister();
                return true;
            }

            return hotkeyWindow.IsRegistered || hotkeyWindow.Register(settings.Hotkey);
        }

        private void SetPaused(bool value)
        {
            paused = value;
            if (!SyncRegistration())
            {
                ShowShortcutUnavailable();
            }

            UpdateUi();
        }

        private void ToggleStartup()
        {
            string error = TryRun(delegate { Startup.SetEnabled(!Startup.IsEnabled); });
            if (error != null)
            {
                ShowBalloon("Couldn't change the startup setting", error, ToolTipIcon.Error);
            }

            startupItem.Checked = Startup.IsEnabled;
        }

        private void ToggleWelcome()
        {
            settings.ShowWelcome = !settings.ShowWelcome;
            string error = TryRun(settings.Save);
            if (error != null)
            {
                ShowBalloon("Couldn't save settings", error, ToolTipIcon.Warning);
            }

            UpdateUi();
        }

        private void ShowShortcutForm()
        {
            if (shortcutForm != null)
            {
                shortcutForm.Activate();
                return;
            }

            shortcutForm = new ShortcutForm(settings.Hotkey, LoadIcon(SystemInformation.IconSize), TryApplyHotkey);
            shortcutForm.FormClosed += delegate
            {
                shortcutForm = null;
                if (!SyncRegistration())
                {
                    ShowShortcutUnavailable();
                }

                UpdateUi();
                trimmer.Schedule();
            };

            // Release the current shortcut so pressing it reaches the recorder instead of centering the dialog.
            SyncRegistration();
            shortcutForm.Show();
            shortcutForm.Activate();
        }

        private void ShowFeedbackForm()
        {
            if (feedbackForm != null)
            {
                feedbackForm.Activate();
                return;
            }

            feedbackForm = new FeedbackForm(LoadIcon(SystemInformation.IconSize));
            feedbackForm.FormClosed += delegate
            {
                feedbackForm = null;
                trimmer.Schedule();
            };
            feedbackForm.Show();
            feedbackForm.Activate();
        }

        private bool TryApplyHotkey(Hotkey candidate)
        {
            // Probe availability; the shortcut is registered for real when the dialog closes.
            if (!hotkeyWindow.Register(candidate))
            {
                return false;
            }

            hotkeyWindow.Unregister();
            settings.Hotkey = candidate;
            string error = TryRun(settings.Save);
            if (error != null)
            {
                ShowBalloon("Couldn't save settings", "The new shortcut works until you exit. " + error, ToolTipIcon.Warning);
            }

            UpdateUi();
            return true;
        }

        private void UpdateUi()
        {
            shortcutLabel.Text = "Center window: " + settings.Hotkey;
            pauseItem.Checked = paused;
            welcomeItem.Checked = settings.ShowWelcome;

            string tip = AppName + (paused ? " (paused)" : ": " + settings.Hotkey);
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void ShowShortcutUnavailable()
        {
            ShowBalloon(
                "Shortcut unavailable",
                settings.Hotkey + " is already used by another app. Right-click this icon and choose Change shortcut.",
                ToolTipIcon.Warning);
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            tray.ShowBalloonTip(BalloonTimeoutMs, title, text, icon);
        }

        /// <summary>Runs a registry or file operation; returns the error message if it failed, otherwise null.</summary>
        private static string TryRun(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                return ex.Message;
            }
            catch (SecurityException ex)
            {
                return ex.Message;
            }
            catch (IOException ex)
            {
                return ex.Message;
            }
            catch (COMException ex)
            {
                // Task Scheduler errors (the Run at startup task).
                return ex.Message;
            }
        }
    }
}
