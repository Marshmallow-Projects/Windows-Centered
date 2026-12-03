using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsCentered
{
    /// <summary>"Suggest a feature" window. Sends the idea to the feedback relay; no GitHub account needed.</summary>
    internal sealed class FeedbackForm : Form
    {
        private const string IssuePrefix = "https://github.com/";

        private readonly TextBox titleBox;
        private readonly TextBox descriptionBox;
        private readonly Label status;
        private readonly LinkLabel issueLink;
        private readonly Button send;
        private readonly Button cancel;

        public FeedbackForm(Icon icon)
        {
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                scale = g.DpiX / 96f;
            }

            int contentWidth = (int)(420 * scale);
            int gap = (int)(8 * scale);

            Text = "Windows-Centered: suggest a feature";
            Icon = icon;
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding((int)(12 * scale));

            Label intro = NewLabel(contentWidth, new Padding(0, 0, 0, gap * 2),
                "What would you like Windows-Centered to do? Your idea is posted publicly on the project's " +
                "GitHub page, so please don't include personal information.");

            Label titleLabel = NewLabel(contentWidth, new Padding(0, 0, 0, gap / 2), "Short summary");
            titleBox = new TextBox { Width = contentWidth, MaxLength = FeedbackClient.TitleMax, Margin = new Padding(0, 0, 0, gap) };

            Label descriptionLabel = NewLabel(contentWidth, new Padding(0, 0, 0, gap / 2), "Details");
            descriptionBox = new TextBox
            {
                Width = contentWidth,
                Height = (int)(130 * scale),
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                MaxLength = FeedbackClient.DescriptionMax,
                Margin = new Padding(0)
            };

            status = NewLabel(contentWidth, new Padding(0, gap, 0, 0),
                "Your app and Windows version are included to help the developers.");
            status.ForeColor = SystemColors.GrayText;

            issueLink = new LinkLabel { AutoSize = true, Text = "View it on GitHub", Visible = false, Margin = new Padding(0, gap / 2, 0, 0) };
            issueLink.LinkClicked += delegate { OpenInBrowser(issueLink.Tag as string); };

            cancel = new Button { Text = "Cancel", AutoSize = true };
            cancel.Click += delegate { Close(); };
            send = new Button { Text = "Send", AutoSize = true };
            send.Click += OnSendClick;

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, gap * 2, 0, 0)
            };
            buttons.Controls.AddRange(new Control[] { cancel, send });

            TableLayoutPanel layout = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };
            layout.Controls.AddRange(new Control[] { intro, titleLabel, titleBox, descriptionLabel, descriptionBox, status, issueLink, buttons });
            Controls.Add(layout);

            CancelButton = cancel;
            ActiveControl = titleBox;
        }

        private static Label NewLabel(int width, Padding margin, string text)
        {
            return new Label { AutoSize = true, MaximumSize = new Size(width, 0), Margin = margin, Text = text };
        }

        private async void OnSendClick(object sender, EventArgs e)
        {
            string title = titleBox.Text.Trim();
            string description = descriptionBox.Text.Trim();
            if (title.Length < FeedbackClient.TitleMin)
            {
                ShowStatus("Please write a short summary (at least " + FeedbackClient.TitleMin + " characters).", true);
                titleBox.Focus();
                return;
            }

            if (description.Length < FeedbackClient.DescriptionMin)
            {
                ShowStatus("Please describe your idea in a few more words.", true);
                descriptionBox.Focus();
                return;
            }

            SetBusy(true);
            ShowStatus("Sending…", false);
            try
            {
                string url = await FeedbackClient.SendAsync(title, description);
                if (IsDisposed)
                {
                    return;
                }

                SetBusy(false);
                ShowStatus("Thanks! Your suggestion was posted.", false);
                if (url.StartsWith(IssuePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    issueLink.Tag = url;
                    issueLink.Visible = true;
                }

                titleBox.ReadOnly = true;
                descriptionBox.ReadOnly = true;
                send.Visible = false;
                cancel.Text = "Close";
                cancel.Focus();
            }
            catch (FeedbackException ex)
            {
                ShowFailure(ex.Message);
            }
            catch (Exception ex)
            {
                // Last-resort guard: an exception escaping an async event handler would end the app.
                ShowFailure("Something went wrong while sending: " + ex.Message);
            }
        }

        private void ShowFailure(string message)
        {
            if (!IsDisposed)
            {
                ShowStatus(message, true);
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            titleBox.ReadOnly = busy;
            descriptionBox.ReadOnly = busy;
            send.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private void ShowStatus(string text, bool isError)
        {
            status.Text = text;
            status.ForeColor = isError ? Color.Firebrick : SystemColors.GrayText;
        }

        /// <summary>
        /// Opens a link through Explorer. The app runs as administrator, and starting the browser
        /// directly would run it as administrator too; Explorer opens it as the normal user instead.
        /// </summary>
        private static void OpenInBrowser(string url)
        {
            if (url == null || !url.StartsWith(IssuePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + url + "\"") { UseShellExecute = false });
            }
            catch (Win32Exception)
            {
                // Nothing useful to do; the issue was still posted.
            }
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
