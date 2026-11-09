#nullable enable
using System;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using MultiTerminal.Docking;
using WeifenLuo.WinFormsUI.Docking;
using Xunit;

namespace MultiTerminal.Tests
{
    /// <summary>
    /// The title of a floating window with several panes (the library's tabs for it sit along the
    /// bottom edge and cannot be moved). The pure facts cover the wording; the window fact runs a real
    /// <see cref="DockPanel"/> and read the window's title after panes move in and out.
    ///
    /// <para>Falsified when written: a one-pane window decorated too (<c>paneCount &lt; 1</c>) turned the
    /// one-pane fact and the window fact red; the count without its minus one turned both wording facts
    /// and the window fact red; not subscribing to the dock panel's layout event, and not decorating at
    /// all, each turned the window fact red. Disabling the blank-title exception for one pane turned its one fact red. The "Panes" fallback for several panes was not broken on its own.</para>
    ///
    /// <para>WHAT IS NOT COVERED: how the title looks in a real title bar and taskbar button (length,
    /// truncation), and a floating window holding panes split side by side, which these facts do not
    /// build. Those are live checks.</para>
    /// </summary>
    public class FloatWindowTitleTests
    {
        [Fact]
        public void One_pane_keeps_the_library_title_unchanged()
        {
            Assert.Equal("Eve", FloatWindowTitle.Compose("Eve", "Eve", 1));
            Assert.Equal(" ", FloatWindowTitle.Compose(" ", null, 1));
        }

        [Fact]
        public void A_one_pane_window_with_a_blank_library_title_shows_the_pane_name()
        {
            Assert.Equal("Eve", FloatWindowTitle.Compose(" ", "Eve", 1));
            Assert.Equal(" ", FloatWindowTitle.Compose(" ", "  ", 1));
        }

        [Fact]
        public void Several_panes_name_the_one_showing_and_count_the_rest()
        {
            Assert.Equal("Eve +1 more", FloatWindowTitle.Compose("Eve", "Eve", 2));
            Assert.Equal("Bob-2 +2 more", FloatWindowTitle.Compose("Eve", "Bob-2", 3));
        }

        [Fact]
        public void Several_panes_are_never_untitled_when_the_library_blanked_the_title()
        {
            Assert.Equal("Eve +1 more", FloatWindowTitle.Compose(" ", "Eve", 2));
            Assert.Equal("Panes +1 more", FloatWindowTitle.Compose(" ", null, 2));
        }

        private sealed class Pane : DockContent
        {
            public Pane(string text)
            {
                DockAreas = DockAreas.Document | DockAreas.Float;
                TabText = text;
                Text = text;
            }
        }

        private static readonly Rectangle FloatBounds = new Rectangle(-19000, -19000, 400, 300);

        private static void OnSta(Action<DockPanel> body)
        {
            ExceptionDispatchInfo? error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), Size = new Size(800, 600) };
                    var panel = new DockPanel { Dock = DockStyle.Fill, Theme = new VS2015DarkTheme(), DocumentStyle = DocumentStyle.DockingWindow };
                    form.Controls.Add(panel);
                    new IndependentFloatWindowFactory(null).InstallOn(panel);
                    form.Show();
                    try { body(panel); }
                    finally { form.Close(); form.Dispose(); }
                }
                catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            error?.Throw();
        }

        [Fact]
        public void A_window_title_follows_panes_docked_into_it_and_out_again()
        {
            OnSta(panel =>
            {
                var eve = new Pane("Eve");
                eve.Show(panel, FloatBounds);
                var window = eve.Pane!.FloatWindow!;
                Application.DoEvents();
                Assert.Equal("Eve", window.Text);

                var bob = new Pane("Bob-2");
                bob.Show(eve.Pane, null);
                Application.DoEvents();
                Assert.Same(window, bob.Pane!.FloatWindow);
                bob.Activate();
                Application.DoEvents();
                Assert.Equal("Bob-2 +1 more", window.Text);

                eve.Activate();
                Application.DoEvents();
                Assert.Equal("Eve +1 more", window.Text);

                bob.DockState = DockState.Document;
                Application.DoEvents();
                Assert.Equal("Eve", window.Text);
            });
        }
    }
}
