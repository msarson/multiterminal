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
    /// What tells MainForm that a pane moved between two floating windows (ticket 49c22594). Such a
    /// pane stays at <see cref="DockState.Float"/>, so its DockStateChanged does not fire. MainForm
    /// subscribes to the content's ParentChanged as well, and this fact runs a real
    /// <see cref="DockPanel"/> to show that ParentChanged does fire for the move. Neither the dock
    /// panel's Layout event nor a floating window's own layout ran for it when tried, so neither is used.
    ///
    /// <para>WHAT IS NOT COVERED: that MainForm's handler then moves the helpers, and a mouse drag (the
    /// fact moves the pane with <c>Show</c>, which the library's drag ends in). Those need a live check
    /// and have not had one.</para>
    /// </summary>
    public class FloatWindowHelperTriggerTests
    {
        private sealed class Pane : DockContent
        {
            public Pane(string text)
            {
                DockAreas = DockAreas.Document | DockAreas.Float;
                TabText = text;
                Text = text;
            }
        }

        private static readonly Rectangle BoundsA = new Rectangle(-19000, -19000, 400, 300);
        private static readonly Rectangle BoundsB = new Rectangle(-18000, -19000, 400, 300);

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
        public void A_pane_moved_between_floating_windows_raises_ParentChanged_but_no_DockStateChanged()
        {
            OnSta(panel =>
            {
                var eve = new Pane("Eve");
                var bob = new Pane("Bob-2");
                var zed = new Pane("Zed");
                eve.Show(panel, BoundsA);
                bob.Show(eve.Pane, null);
                zed.Show(panel, BoundsB);
                Application.DoEvents();
                var windowA = eve.Pane!.FloatWindow!;
                var windowB = zed.Pane!.FloatWindow!;
                Assert.NotSame(windowA, windowB);
                Assert.Same(windowA, bob.Pane!.FloatWindow);

                int stateChanges = 0;
                int parentChanges = 0;
                bob.DockStateChanged += (_, _) => stateChanges++;
                bob.ParentChanged += (_, _) => parentChanges++;

                // Bob's tab leaves Eve's window for Zed's: Float to Float.
                bob.Show(zed.Pane, null);
                Application.DoEvents();

                Assert.Same(windowB, bob.Pane!.FloatWindow);
                Assert.Equal(DockState.Float, bob.DockState);
                Assert.Equal(0, stateChanges);
                Assert.True(parentChanges > 0, "ParentChanged did not fire when the pane moved between floating windows");
            });
        }
    }
}
