using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MultiTerminal.Services;

namespace MultiTerminal.Dialogs
{
    /// <summary>
    /// Shown while MT closes, so the wait has something to look at: the projects still being saved
    /// (<see cref="ClosingProgress"/> decides what it says) and a button to skip the rest. Its reporting
    /// methods can be called from any thread and do nothing once the window is gone, because a close
    /// that skipped the wait leaves the save running behind it.
    /// </summary>
    internal sealed class ClosingWindow : Form
    {
        private readonly ClosingProgress _progress = new();
        private readonly Label _status;
        private readonly ListBox _projects;
        private readonly Button _closeNow;

        internal ClosingWindow(bool isDark, Action closeNow)
        {
            Text = "Closing MultiTerminal";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 250);
            Padding = new Padding(12);

            var back = isDark ? Color.FromArgb(30, 30, 30) : Color.FromArgb(240, 240, 240);
            var fore = isDark ? Color.FromArgb(230, 230, 230) : Color.FromArgb(30, 30, 30);
            var soft = isDark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(90, 90, 90);
            BackColor = back;
            ForeColor = fore;

            _status = new Label { Dock = DockStyle.Top, Height = 28, AutoEllipsis = true, ForeColor = fore };

            _projects = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = isDark ? Color.FromArgb(45, 45, 48) : Color.White,
                ForeColor = fore,
                SelectionMode = SelectionMode.None,
                IntegralHeight = false,
            };

            var hint = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = soft,
                Text = "Close now skips the rest. Registered projects catch up when MT next starts.",
            };

            _closeNow = new Button
            {
                Text = "Close now",
                Dock = DockStyle.Bottom,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = isDark ? Color.FromArgb(62, 62, 66) : Color.FromArgb(225, 225, 225),
                ForeColor = fore,
            };
            _closeNow.Click += (_, _) =>
            {
                _closeNow.Enabled = false;
                closeNow();
            };

            Controls.Add(_projects);
            Controls.Add(_status);
            Controls.Add(hint);
            Controls.Add(_closeNow);

            ApplyProgress();
        }

        /// <summary>Whether the teardown has started, because the saves ended or the Owner skipped them.</summary>
        internal bool IsStopping => _progress.Stage == ClosingStage.StoppingTerminals;

        /// <summary>Shows the window over the middle of <paramref name="owner"/>.</summary>
        internal void ShowOver(Form owner)
        {
            var area = owner.WindowState == FormWindowState.Minimized ? Screen.FromControl(owner).WorkingArea : owner.Bounds;
            Location = new Point(area.Left + ((area.Width - Width) / 2), area.Top + ((area.Height - Height) / 2));
            Show(owner);
            Refresh();
        }

        /// <summary>The saves about to run, one folder per save.</summary>
        internal void SetProjects(IReadOnlyList<string> folders) => Post(() => _progress.SetProjects(folders));

        /// <summary>The save at <paramref name="index"/> of the list given to <see cref="SetProjects"/> is over.</summary>
        internal void MarkDone(int index) => Post(() => _progress.MarkDone(index));

        /// <summary>
        /// The terminals are being stopped. Called on the UI thread, which then stays busy until MT
        /// exits, so this paints at once rather than waiting for the message loop.
        /// </summary>
        internal void BeginStopping()
        {
            _progress.BeginStopping();
            if (IsDisposed) return;
            ApplyProgress();
            Refresh();
        }

        /// <summary>
        /// Alt+F4 reaches this window even with no control box, and it has focus. Closing only the list
        /// would leave MT closing with nothing to show for it, so it counts as Close now.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                _closeNow.PerformClick();
                return;
            }

            base.OnFormClosing(e);
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _status.Dispose();
                _projects.Dispose();
                _closeNow.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Post(Action change)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(() =>
                {
                    if (IsDisposed) return;
                    change();
                    ApplyProgress();
                });
            }
            catch (InvalidOperationException)
            {
                // The handle went between the check and the call (ObjectDisposedException derives from
                // this): MT is exiting and nobody is left to look at the list.
            }
        }

        private void ApplyProgress()
        {
            _status.Text = _progress.Status;
            _closeNow.Enabled = _closeNow.Enabled && _progress.CanSkip;

            _projects.BeginUpdate();
            _projects.Items.Clear();
            foreach (string project in _progress.Waiting) _projects.Items.Add(project);
            _projects.EndUpdate();
        }
    }
}
