using System;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>A hidden message-only window that owns the global shortcut and raises <see cref="Pressed"/>.</summary>
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int HotkeyId = 1;
        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        private bool registered;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams { Parent = HWND_MESSAGE });
        }

        public event EventHandler Pressed;

        public bool IsRegistered
        {
            get { return registered; }
        }

        /// <summary>Replaces any current registration. Returns false if another app already owns the shortcut.</summary>
        public bool Register(Hotkey hotkey)
        {
            Unregister();
            registered = NativeMethods.RegisterHotKey(
                Handle, HotkeyId, (uint)hotkey.Modifiers | NativeMethods.MOD_NOREPEAT, (uint)hotkey.Key);
            return registered;
        }

        public void Unregister()
        {
            if (registered)
            {
                NativeMethods.UnregisterHotKey(Handle, HotkeyId);
                registered = false;
            }
        }

        public void Dispose()
        {
            Unregister();
            DestroyHandle();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                EventHandler handler = Pressed;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }

                return;
            }

            base.WndProc(ref m);
        }
    }
}
