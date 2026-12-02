using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>Dialog for recording a new global shortcut.</summary>
    internal sealed class ShortcutForm : Form
    {
        private const string Hint = "Use at least one of Ctrl, Alt or Win, plus another key.";

        private readonly Func<Hotkey, bool> tryApply;
        private readonly HotkeyBox box;
        private readonly Label status;

        /// <param name="tryApply">Applies and saves a shortcut; returns false if another app already uses it.</param>
        public ShortcutForm(Hotkey current, Icon icon, Func<Hotkey, bool> tryApply)
        {
            this.tryApply = tryApply;

            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                scale = g.DpiX / 96f;
            }

            int contentWidth = (int)(340 * scale);
            int gap = (int)(8 * scale);

            Text = "Windows-Centered: change shortcut";
            Icon = icon;
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding((int)(12 * scale));

            Label prompt = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(contentWidth, 0),
                Margin = new Padding(0, 0, 0, gap),
                Text = "Press the keys you want to use to center the active window."
            };

            box = new HotkeyBox { Width = contentWidth, Margin = new Padding(0) };
            box.Value = current;
            box.ValueChanged += delegate { SetStatus("Click Save to use " + box.Value + ".", false); };
            box.InvalidCombination += delegate { SetStatus(Hint, true); };

            status = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(contentWidth, 0),
                Margin = new Padding(0, gap, 0, gap * 2)
            };
            SetStatus(Hint, false);

            Button cancel = new Button { Text = "Cancel", AutoSize = true };
            cancel.Click += delegate { Close(); };

            Button save = new Button { Text = "Save", AutoSize = true };
            save.Click += delegate { Save(); };

            Button reset = new Button { Text = "Reset to " + Hotkey.Default, AutoSize = true };
            reset.Click += delegate
            {
                box.Value = Hotkey.Default;
                SetStatus("Click Save to use " + box.Value + ".", false);
                box.Focus();
            };

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            buttons.Controls.AddRange(new Control[] { cancel, save, reset });

            TableLayoutPanel layout = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };
            layout.Controls.Add(prompt);
            layout.Controls.Add(box);
            layout.Controls.Add(status);
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            AcceptButton = save;
            CancelButton = cancel;
            ActiveControl = box;
        }

        private void Save()
        {
            Hotkey hotkey = box.Value;
            if (!hotkey.IsValid)
            {
                SetStatus(Hint, true);
            }
            else if (!tryApply(hotkey))
            {
                SetStatus(hotkey + " is already used by Windows or another app. Try a different shortcut.", true);
            }
            else
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            box.Focus();
        }

        private void SetStatus(string text, bool isError)
        {
            status.Text = text;
            status.ForeColor = isError ? Color.Firebrick : SystemColors.GrayText;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Icon != null)
            {
                Icon.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
