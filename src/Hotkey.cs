using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>Modifier flags, using the same values RegisterHotKey expects.</summary>
    [Flags]
    internal enum HotkeyModifiers : uint
    {
        None = 0,
        Alt = 0x0001,
        Control = 0x0002,
        Shift = 0x0004,
        Win = 0x0008
    }

    /// <summary>A global shortcut: modifier keys plus one non-modifier key, e.g. "Win+Alt+C".</summary>
    internal struct Hotkey : IEquatable<Hotkey>
    {
        public static readonly Hotkey Default = new Hotkey(HotkeyModifiers.Win | HotkeyModifiers.Alt, Keys.C);

        // Friendlier names for keys whose Keys enum name is cryptic or ambiguous (Next == PageDown, etc.).
        private static readonly Dictionary<Keys, string> FriendlyNames = new Dictionary<Keys, string>
        {
            { Keys.Return, "Enter" },
            { Keys.Back, "Backspace" },
            { Keys.Prior, "PageUp" },
            { Keys.Next, "PageDown" },
            { Keys.Capital, "CapsLock" },
            { Keys.Snapshot, "PrintScreen" },
            { Keys.Scroll, "ScrollLock" }
        };

        private readonly HotkeyModifiers modifiers;
        private readonly Keys key;

        public Hotkey(HotkeyModifiers modifiers, Keys key)
        {
            this.modifiers = modifiers;
            this.key = key & Keys.KeyCode;
        }

        public HotkeyModifiers Modifiers
        {
            get { return modifiers; }
        }

        public Keys Key
        {
            get { return key; }
        }

        /// <summary>True when the shortcut has Ctrl, Alt or Win plus one non-modifier key.</summary>
        public bool IsValid
        {
            get
            {
                const HotkeyModifiers required = HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win;
                return (modifiers & required) != 0 && key != Keys.None && !IsModifierKey(key);
            }
        }

        public static bool IsModifierKey(Keys k)
        {
            switch (k & Keys.KeyCode)
            {
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.LWin:
                case Keys.RWin:
                    return true;
                default:
                    return false;
            }
        }

        public static string FormatModifiers(HotkeyModifiers m)
        {
            List<string> parts = new List<string>(4);
            if ((m & HotkeyModifiers.Win) != 0) parts.Add("Win");
            if ((m & HotkeyModifiers.Control) != 0) parts.Add("Ctrl");
            if ((m & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
            if ((m & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
            return string.Join("+", parts);
        }

        public override string ToString()
        {
            string mods = FormatModifiers(modifiers);
            string name = KeyName(key);
            return mods.Length == 0 ? name : mods + "+" + name;
        }

        /// <summary>Parses the format produced by <see cref="ToString"/>; case-insensitive.</summary>
        public static bool TryParse(string text, out Hotkey hotkey)
        {
            hotkey = default(Hotkey);
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string[] parts = text.Split('+');
            HotkeyModifiers mods = HotkeyModifiers.None;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    case "win":
                        mods |= HotkeyModifiers.Win;
                        break;
                    case "ctrl":
                    case "control":
                        mods |= HotkeyModifiers.Control;
                        break;
                    case "alt":
                        mods |= HotkeyModifiers.Alt;
                        break;
                    case "shift":
                        mods |= HotkeyModifiers.Shift;
                        break;
                    default:
                        return false;
                }
            }

            Keys parsedKey;
            if (!TryParseKey(parts[parts.Length - 1].Trim(), out parsedKey))
            {
                return false;
            }

            Hotkey result = new Hotkey(mods, parsedKey);
            if (!result.IsValid)
            {
                return false;
            }

            hotkey = result;
            return true;
        }

        private static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9)
            {
                return ((char)('0' + (k - Keys.D0))).ToString();
            }

            string friendly;
            return FriendlyNames.TryGetValue(k, out friendly) ? friendly : k.ToString();
        }

        private static bool TryParseKey(string s, out Keys key)
        {
            key = Keys.None;
            if (s.Length == 1 && s[0] >= '0' && s[0] <= '9')
            {
                key = Keys.D0 + (s[0] - '0');
                return true;
            }

            foreach (KeyValuePair<Keys, string> pair in FriendlyNames)
            {
                if (string.Equals(pair.Value, s, StringComparison.OrdinalIgnoreCase))
                {
                    key = pair.Key;
                    return true;
                }
            }

            // Reject numbers ("67") and flag combinations ("C, Alt") that Enum.TryParse would accept.
            int number;
            if (s.Length == 0 || int.TryParse(s, out number) || s.IndexOf(',') >= 0)
            {
                return false;
            }

            return Enum.TryParse(s, true, out key) && Enum.IsDefined(typeof(Keys), key) && (key & ~Keys.KeyCode) == 0;
        }

        public bool Equals(Hotkey other)
        {
            return modifiers == other.modifiers && key == other.key;
        }

        public override bool Equals(object obj)
        {
            return obj is Hotkey && Equals((Hotkey)obj);
        }

        public override int GetHashCode()
        {
            return ((int)modifiers << 16) ^ (int)key;
        }

        public static bool operator ==(Hotkey a, Hotkey b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(Hotkey a, Hotkey b)
        {
            return !a.Equals(b);
        }
    }
}
