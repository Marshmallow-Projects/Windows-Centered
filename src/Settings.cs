using System;
using System.IO;

namespace WindowsCentered
{
    /// <summary>User settings, stored as key=value lines in %APPDATA%\Windows-Centered\settings.ini.</summary>
    internal sealed class Settings
    {
        private const string HotkeyKey = "hotkey";
        private const string ShowWelcomeKey = "showWelcome";

        public Hotkey Hotkey = Hotkey.Default;

        /// <summary>Show the "Windows-Centered is running" notification when started by hand.</summary>
        public bool ShowWelcome = true;

        /// <summary>True when no settings file existed yet, i.e. this is the first time the app runs.</summary>
        public bool IsFirstRun { get; private set; }

        public static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Windows-Centered",
                    "settings.ini");
            }
        }

        /// <summary>Loads settings. A missing or unreadable file, or an invalid value, falls back to the default.</summary>
        public static Settings Load()
        {
            Settings settings = new Settings();
            if (!File.Exists(FilePath))
            {
                settings.IsFirstRun = true;
                return settings;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(FilePath);
            }
            catch (IOException)
            {
                return settings;
            }
            catch (UnauthorizedAccessException)
            {
                return settings;
            }

            foreach (string raw in lines)
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || eq <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                Hotkey parsedHotkey;
                bool parsedBool;
                if (string.Equals(key, HotkeyKey, StringComparison.OrdinalIgnoreCase) && Hotkey.TryParse(value, out parsedHotkey))
                {
                    settings.Hotkey = parsedHotkey;
                }
                else if (string.Equals(key, ShowWelcomeKey, StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out parsedBool))
                {
                    settings.ShowWelcome = parsedBool;
                }
            }

            return settings;
        }

        /// <summary>Writes the settings file. Throws IOException or UnauthorizedAccessException on failure.</summary>
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(
                FilePath,
                "# Windows-Centered settings\r\n" +
                HotkeyKey + "=" + Hotkey + "\r\n" +
                ShowWelcomeKey + "=" + (ShowWelcome ? "true" : "false") + "\r\n");
        }
    }
}
