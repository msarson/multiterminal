#nullable enable
using System;
using System.Collections.Generic;

namespace MultiTerminal.Docking
{
    /// <summary>
    /// Which window each helper pane belongs in, so a helper lives where its PM lives (ticket 49c22594).
    /// Pure: MainForm describes where panes are, this answers who moves where. A window is any object
    /// compared with <see cref="EqualityComparer{T}.Default"/>: the main window is the one value passed
    /// to the constructor, every other value is a floating window.
    ///
    /// <para><b>The link is the proven one.</b> A helper is registered here only when the caller has the
    /// spawner's DocId from the launch nonce (the same proof SpawnedPaneRegistry and PaneLaunchTracker
    /// use). Nothing here takes a name, so a typed spawner name cannot pull a pane into another window.</para>
    ///
    /// <para><b>Following is judged by where the helper is, not by which gesture moved it.</b> DockPanelSuite
    /// has no event for "dragged from one floating window to another", so the tracker remembers where it
    /// last put each helper. At <see cref="Reconcile"/> a helper found anywhere else was moved by the
    /// Owner, and it stops following for good. A helper torn off on purpose, dragged out of its PM's
    /// window, or dragged into another window all read the same way, and dragging it back does not make
    /// it follow again. The exception is a helper found in its PM's own window: the PM and helper moved
    /// together (a whole window docked back, say), so it keeps following and nothing is moved.</para>
    ///
    /// <para>A PM that is closed or gone (<see cref="Forget"/>) leaves its helpers where they are, and they
    /// stop following; a PM whose window is unknown (hidden) moves nobody.</para>
    /// </summary>
    public sealed class HelperWindowFollow<TWindow>
        where TWindow : class
    {
        private readonly TWindow _main;
        private readonly Dictionary<string, Follower> _followers = new Dictionary<string, Follower>(StringComparer.Ordinal);

        private sealed class Follower
        {
            public Follower(string pmId, TWindow placedIn)
            {
                PmId = pmId;
                PlacedIn = placedIn;
            }

            public string PmId { get; }

            public TWindow PlacedIn { get; set; }
        }

        /// <summary>One move <see cref="Reconcile"/> asks for: put <see cref="HelperId"/> in <see cref="Target"/>.</summary>
        public readonly record struct Move(string HelperId, TWindow Target, string PmId);

        /// <param name="mainWindow">The value that stands for the main window.</param>
        public HelperWindowFollow(TWindow mainWindow)
        {
            _main = mainWindow ?? throw new ArgumentNullException(nameof(mainWindow));
        }

        /// <summary>Helpers currently following a PM.</summary>
        public int Count => _followers.Count;

        /// <summary>Whether <paramref name="helperId"/> is following its PM now.</summary>
        public bool IsFollowing(string? helperId) => helperId != null && _followers.ContainsKey(helperId);

        /// <summary>True when <paramref name="window"/> is a floating window, not the main one.</summary>
        public bool IsFloat(TWindow? window) => window != null && !EqualityComparer<TWindow>.Default.Equals(window, _main);

        /// <summary>
        /// The floating window a new helper of <paramref name="pmId"/> opens in, or null when it opens by
        /// the ordinary placement (the PM is docked, or its window is unknown).
        /// </summary>
        public TWindow? OpenIn(string? pmId, Func<string, TWindow?> windowOf)
        {
            ArgumentNullException.ThrowIfNull(windowOf);
            if (string.IsNullOrEmpty(pmId)) return null;
            var window = windowOf(pmId);
            return IsFloat(window) ? window : null;
        }

        /// <summary>
        /// Registers <paramref name="helperId"/> as following <paramref name="pmId"/>, now in
        /// <paramref name="helperWindow"/>. Ignored without both ids, or when the helper is its own PM. The
        /// caller registers only a helper whose spawner it has proven.
        /// </summary>
        public void Follow(string? helperId, string? pmId, TWindow? helperWindow)
        {
            if (string.IsNullOrEmpty(helperId) || string.IsNullOrEmpty(pmId) || helperWindow == null) return;
            if (string.Equals(helperId, pmId, StringComparison.Ordinal)) return;
            _followers[helperId] = new Follower(pmId, helperWindow);
        }

        /// <summary>
        /// A pane left the dock for good. As a helper it stops following; as a PM its helpers stop
        /// following and stay wherever they are.
        /// </summary>
        public void Forget(string? paneId)
        {
            if (string.IsNullOrEmpty(paneId)) return;
            _followers.Remove(paneId);
            var orphans = new List<string>();
            foreach (var kv in _followers)
            {
                if (string.Equals(kv.Value.PmId, paneId, StringComparison.Ordinal)) orphans.Add(kv.Key);
            }

            foreach (var id in orphans) _followers.Remove(id);
        }

        /// <summary>
        /// Brings the helpers to their PMs. <paramref name="windowOf"/> says where a pane is now (null:
        /// not known). A helper found somewhere other than where it was last put stops following; a
        /// helper whose PM is elsewhere is returned in <paramref name="moves"/> and recorded as put there,
        /// so the caller's move is not read as the Owner's next time (a move that then fails reads as the
        /// Owner's, and the helper stays where it is). A PM that is itself a helper is followed in turn,
        /// so the answer is complete after one call.
        /// </summary>
        public List<Move> Reconcile(Func<string, TWindow?> windowOf)
        {
            ArgumentNullException.ThrowIfNull(windowOf);
            var moves = new List<Move>();
            var placedThisCall = new Dictionary<string, TWindow>(StringComparer.Ordinal);

            TWindow? Where(string id) => placedThisCall.TryGetValue(id, out var w) ? w : windowOf(id);

            for (int pass = 0; pass <= _followers.Count; pass++)
            {
                bool changed = false;
                foreach (var kv in new List<KeyValuePair<string, Follower>>(_followers))
                {
                    string helperId = kv.Key;
                    var follower = kv.Value;
                    var actual = Where(helperId);
                    if (actual == null) continue;

                    var target = Where(follower.PmId);

                    if (!EqualityComparer<TWindow>.Default.Equals(actual, follower.PlacedIn))
                    {
                        // Not where MT put it. In the PM's own window it still follows: the PM and the
                        // helper moved together (a whole window docked back, Dock back on its window), and
                        // nothing is left to move. Anywhere else, the Owner moved it.
                        if (target != null && EqualityComparer<TWindow>.Default.Equals(actual, target))
                        {
                            follower.PlacedIn = actual;
                        }
                        else
                        {
                            _followers.Remove(helperId);
                            changed = true;
                        }

                        continue;
                    }

                    if (target == null || EqualityComparer<TWindow>.Default.Equals(target, actual)) continue;

                    follower.PlacedIn = target;
                    placedThisCall[helperId] = target;
                    moves.Add(new Move(helperId, target, follower.PmId));
                    changed = true;
                }

                if (!changed) break;
            }

            return moves;
        }
    }

    /// <summary>
    /// What a restart does with a helper resumed with its PM (ticket 49c22594). Pure.
    ///
    /// <para>layout.xml already restores each pane into the window it was saved in, and a resumed helper
    /// is moved into its restored pane. That saved place is the truth about what the Owner arranged: a
    /// helper saved in its PM's window follows again; one saved somewhere else was torn off or dragged
    /// out on purpose (or was saved by a version before this feature), and stays there, not following.
    /// A helper with no restored pane (a crash left layout.xml older than the session, or the layout
    /// has no pane for it) has no saved place, so it opens in its PM's window.</para>
    /// </summary>
    public static class HelperRestorePlacement
    {
        /// <summary>Where a resumed helper goes and whether it follows its PM from then on.</summary>
        public enum Outcome
        {
            /// <summary>No restored pane: open it in the PM's window and follow.</summary>
            OpenInPmWindow,

            /// <summary>Restored into the PM's window: leave it and follow.</summary>
            StayAndFollow,

            /// <summary>Restored in another window: leave it and do not follow.</summary>
            StayDetached,
        }

        /// <param name="restoredWindow">The window of the helper's restored pane, or null when it has none.</param>
        /// <param name="pmWindow">The PM's window; null when unknown, which counts as "not the same window".</param>
        public static Outcome Decide<TWindow>(TWindow? restoredWindow, TWindow? pmWindow)
            where TWindow : class
        {
            if (restoredWindow == null) return Outcome.OpenInPmWindow;
            return pmWindow != null && EqualityComparer<TWindow>.Default.Equals(restoredWindow, pmWindow)
                ? Outcome.StayAndFollow
                : Outcome.StayDetached;
        }
    }
}
