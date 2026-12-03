using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>A text box that records a key combination instead of accepting text.</summary>
    internal sealed class HotkeyBox : TextBox
    {
        private Hotkey value;

        public HotkeyBox()
        {
            ReadOnly = true;
            ShortcutsEnabled = false;
            BackColor = SystemColors.Window;
            TextAlign = HorizontalAlignment.Center;
        }

        /// <summary>Raised when a valid combination is recorded.</summary>
        public event EventHandler ValueChanged;

        /// <summary>Raised when a combination without Ctrl, Alt or Win is pressed.</summary>
        public event EventHandler InvalidCombination;

        public Hotkey Value
        {
            get
            {
                return value;
            }

            set
            {
                this.value = value;
                Text = value.ToString();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            HotkeyModifiers mods = ModifiersFrom(keyData);

            // Leave Esc, Enter and Tab to the dialog so it stays keyboard-navigable.
            bool plain = mods == HotkeyModifiers.None || (mods == HotkeyModifiers.Shift && key == Keys.Tab);
            if (plain && (key == Keys.Escape || key == Keys.Enter || key == Keys.Tab))
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }

            if (Hotkey.IsModifierKey(key))
            {
                Text = Hotkey.FormatModifiers(mods) + "+…";
                return true;
            }

            Hotkey candidate = new Hotkey(mods, key);
            if (candidate.IsValid)
            {
                Value = candidate;
                Raise(ValueChanged);
            }
            else
            {
                Text = candidate.ToString();
                Raise(InvalidCombination);
            }

            return true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);

            // The box shows a recorded shortcut, not editable text, so don't highlight it as a selection.
            Select(TextLength, 0);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);

            // Once every modifier is released, show the last valid combination again.
            if (ModifiersFrom(Control.ModifierKeys) == HotkeyModifiers.None)
            {
                Text = value.ToString();
            }
        }

        protected override void WndProc(ref Message m)
        {
            // Swallow Alt key-ups so a lone Alt tap doesn't put the dialog into menu mode.
            if (m.Msg == NativeMethods.WM_SYSKEYUP)
            {
                OnKeyUp(new KeyEventArgs((Keys)m.WParam.ToInt32() | Control.ModifierKeys));
                return;
            }

            base.WndProc(ref m);
        }

        private static HotkeyModifiers ModifiersFrom(Keys keys)
        {
            HotkeyModifiers m = HotkeyModifiers.None;
            if ((keys & Keys.Control) != 0) m |= HotkeyModifiers.Control;
            if ((keys & Keys.Alt) != 0) m |= HotkeyModifiers.Alt;
            if ((keys & Keys.Shift) != 0) m |= HotkeyModifiers.Shift;

            // WinForms doesn't track the Windows key as a modifier, so ask the keyboard state directly.
            if (NativeMethods.GetKeyState(NativeMethods.VK_LWIN) < 0 || NativeMethods.GetKeyState(NativeMethods.VK_RWIN) < 0)
            {
                m |= HotkeyModifiers.Win;
            }

            return m;
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
