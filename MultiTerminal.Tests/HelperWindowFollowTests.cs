#nullable enable
using System.Collections.Generic;
using System.Linq;
using MultiTerminal.Docking;
using Xunit;

namespace MultiTerminal.Tests
{
    /// <summary>
    /// <see cref="HelperWindowFollow{TWindow}"/> and <see cref="HelperRestorePlacement"/> (ticket
    /// 49c22594): which window a helper belongs in. Windows are plain strings and panes plain ids; no
    /// DockPanel. These facts cover the decisions only. That MainForm reads the real windows, performs
    /// the moves and keeps focus needs a live check and has not had one.
    /// </summary>
    public class HelperWindowFollowTests
    {
        private const string Main = "main";

        // Where each pane is. A test edits it to stand for "the Owner dragged it" or "the PM was torn off".
        private readonly Dictionary<string, string> _at = new();

        private string? WindowOf(string id) => _at.TryGetValue(id, out var w) ? w : null;

        private static HelperWindowFollow<string> NewTracker() => new(Main);

        /// <summary>Applies the moves the way MainForm does, so the next Reconcile sees them.</summary>
        private void Apply(IEnumerable<HelperWindowFollow<string>.Move> moves)
        {
            foreach (var m in moves) _at[m.HelperId] = m.Target;
        }

        // ---- item 0: where a new helper opens ----

        [Fact]
        public void A_helper_of_a_PM_in_a_floating_window_opens_in_that_window()
        {
            _at["pm"] = "W1";
            Assert.Equal("W1", NewTracker().OpenIn("pm", WindowOf));
        }

        [Fact]
        public void A_helper_of_a_docked_PM_opens_by_the_ordinary_placement()
        {
            _at["pm"] = Main;
            Assert.Null(NewTracker().OpenIn("pm", WindowOf));
        }

        [Fact]
        public void A_spawn_with_no_proven_PM_or_an_unknown_PM_opens_by_the_ordinary_placement()
        {
            _at["pm"] = "W1";
            var tracker = NewTracker();
            Assert.Null(tracker.OpenIn(null, WindowOf));
            Assert.Null(tracker.OpenIn("", WindowOf));
            Assert.Null(tracker.OpenIn("someone-else", WindowOf));
        }

        // ---- item 1: tear-off, dock back, stop following ----

        [Fact]
        public void Tearing_the_PM_off_moves_its_helpers_into_its_window_and_docking_it_back_brings_them_back()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h1"] = Main;
            _at["h2"] = Main;
            tracker.Follow("h1", "pm", Main);
            tracker.Follow("h2", "pm", Main);

            _at["pm"] = "W1";
            var moves = tracker.Reconcile(WindowOf);
            Assert.Equal(new[] { "h1", "h2" }, moves.Select(m => m.HelperId).OrderBy(x => x));
            Assert.All(moves, m => Assert.Equal("W1", m.Target));
            Apply(moves);

            _at["pm"] = Main;
            moves = tracker.Reconcile(WindowOf);
            Assert.Equal(2, moves.Count);
            Assert.All(moves, m => Assert.Equal(Main, m.Target));
            Apply(moves);

            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.Equal(2, tracker.Count);
        }

        [Fact]
        public void Only_the_PMs_own_helpers_move()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["other-pm"] = Main;
            _at["mine"] = Main;
            _at["theirs"] = Main;
            tracker.Follow("mine", "pm", Main);
            tracker.Follow("theirs", "other-pm", Main);

            _at["pm"] = "W1";
            var moves = tracker.Reconcile(WindowOf);

            Assert.Equal("mine", Assert.Single(moves).HelperId);
        }

        [Fact]
        public void A_helper_torn_off_on_purpose_stops_following_even_when_the_PM_moves_afterwards()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            tracker.Follow("h", "pm", Main);

            _at["h"] = "W-own";
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.False(tracker.IsFollowing("h"));

            _at["pm"] = "W1";
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.Equal("W-own", _at["h"]);
        }

        [Fact]
        public void A_helper_dragged_out_of_its_PMs_window_stops_following()
        {
            var tracker = NewTracker();
            _at["pm"] = "W1";
            _at["h"] = "W1";
            tracker.Follow("h", "pm", "W1");

            _at["h"] = Main;
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.False(tracker.IsFollowing("h"));

            _at["pm"] = Main;
            _at["h"] = "W2";
            Assert.Empty(tracker.Reconcile(WindowOf));
        }

        [Fact]
        public void A_helper_that_stopped_following_does_not_start_again_when_it_is_dragged_back()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            tracker.Follow("h", "pm", Main);

            _at["h"] = "W-own";
            tracker.Reconcile(WindowOf);
            _at["h"] = Main;
            tracker.Reconcile(WindowOf);

            _at["pm"] = "W1";
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.Equal(Main, _at["h"]);
        }

        [Fact]
        public void A_PM_and_helper_that_change_window_together_still_follow_the_next_tear_off()
        {
            var tracker = NewTracker();
            _at["pm"] = "W1";
            _at["h"] = "W1";
            tracker.Follow("h", "pm", "W1");

            // Dock back on the whole window: both land in the main window, nothing for MT to move.
            _at["pm"] = Main;
            _at["h"] = Main;
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.True(tracker.IsFollowing("h"));

            _at["pm"] = "W2";
            var move = Assert.Single(tracker.Reconcile(WindowOf));
            Assert.Equal(("h", "W2"), (move.HelperId, move.Target));
        }

        [Fact]
        public void A_helper_dragged_out_and_back_into_its_PMs_window_stays_detached_once_the_drag_out_was_seen()
        {
            var tracker = NewTracker();
            _at["pm"] = "W1";
            _at["h"] = "W1";
            tracker.Follow("h", "pm", "W1");

            _at["h"] = Main;
            tracker.Reconcile(WindowOf);
            _at["h"] = "W1";
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.False(tracker.IsFollowing("h"));

            _at["pm"] = Main;
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.Equal("W1", _at["h"]);
        }

        [Fact]
        public void A_move_the_caller_made_is_not_taken_for_the_Owners()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            tracker.Follow("h", "pm", Main);

            _at["pm"] = "W1";
            Apply(tracker.Reconcile(WindowOf));
            Assert.True(tracker.IsFollowing("h"));

            // A second reconcile with nothing changed neither moves nor detaches.
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.True(tracker.IsFollowing("h"));
        }

        [Fact]
        public void A_move_that_failed_leaves_the_helper_where_it_was_and_it_stops_following()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            tracker.Follow("h", "pm", Main);

            _at["pm"] = "W1";
            Assert.Single(tracker.Reconcile(WindowOf));
            // The caller's Show threw, so "h" is still in the main window.
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.False(tracker.IsFollowing("h"));
        }

        [Fact]
        public void A_PM_whose_window_is_unknown_moves_nobody()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            tracker.Follow("h", "pm", Main);

            _at.Remove("pm");
            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.True(tracker.IsFollowing("h"));
        }

        [Fact]
        public void A_closed_PM_leaves_its_helpers_where_they_are_and_they_stop_following()
        {
            var tracker = NewTracker();
            _at["pm"] = "W1";
            _at["h"] = "W1";
            tracker.Follow("h", "pm", "W1");

            tracker.Forget("pm");
            _at.Remove("pm");

            Assert.Empty(tracker.Reconcile(WindowOf));
            Assert.False(tracker.IsFollowing("h"));
            Assert.Equal("W1", _at["h"]);
        }

        [Fact]
        public void A_closed_helper_is_forgotten_and_the_PM_keeps_the_others()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["a"] = Main;
            _at["b"] = Main;
            tracker.Follow("a", "pm", Main);
            tracker.Follow("b", "pm", Main);

            tracker.Forget("a");
            _at.Remove("a");
            _at["pm"] = "W1";

            Assert.Equal("b", Assert.Single(tracker.Reconcile(WindowOf)).HelperId);
        }

        [Fact]
        public void A_helper_of_a_helper_follows_the_chain_in_one_call()
        {
            var tracker = NewTracker();
            _at["pm"] = Main;
            _at["h"] = Main;
            _at["hh"] = Main;
            // hh is registered first: a single pass in that order sees h still in the main window and
            // would leave hh behind; only a second pass moves it.
            tracker.Follow("hh", "h", Main);
            tracker.Follow("h", "pm", Main);

            _at["pm"] = "W1";
            var moves = tracker.Reconcile(WindowOf);

            Assert.Equal(new[] { "h", "hh" }, moves.Select(m => m.HelperId).OrderBy(x => x));
            Assert.All(moves, m => Assert.Equal("W1", m.Target));
            // h moves before hh, and each move names the PM whose pane it joins.
            Assert.Equal(new[] { ("h", "pm"), ("hh", "h") }, moves.Select(m => (m.HelperId, m.PmId)));
        }

        [Fact]
        public void Follow_ignores_a_missing_link()
        {
            var tracker = NewTracker();
            tracker.Follow(null, "pm", Main);
            tracker.Follow("h", null, Main);
            tracker.Follow("h", "", Main);
            tracker.Follow("h", "h", Main);
            tracker.Follow("h", "pm", null);
            Assert.Equal(0, tracker.Count);
        }

        // ---- item 2: restart ----

        [Fact]
        public void A_resumed_helper_with_no_restored_pane_opens_in_its_PMs_window()
        {
            Assert.Equal(HelperRestorePlacement.Outcome.OpenInPmWindow, HelperRestorePlacement.Decide(null, "W1"));
        }

        [Fact]
        public void A_resumed_helper_restored_into_its_PMs_window_follows_again()
        {
            Assert.Equal(HelperRestorePlacement.Outcome.StayAndFollow, HelperRestorePlacement.Decide("W1", "W1"));
            Assert.Equal(HelperRestorePlacement.Outcome.StayAndFollow, HelperRestorePlacement.Decide(Main, Main));
        }

        [Fact]
        public void A_resumed_helper_restored_in_another_window_stays_there_and_does_not_follow()
        {
            Assert.Equal(HelperRestorePlacement.Outcome.StayDetached, HelperRestorePlacement.Decide("W2", "W1"));
            Assert.Equal(HelperRestorePlacement.Outcome.StayDetached, HelperRestorePlacement.Decide(Main, "W1"));
            Assert.Equal(HelperRestorePlacement.Outcome.StayDetached, HelperRestorePlacement.Decide("W1", Main));
            Assert.Equal(HelperRestorePlacement.Outcome.StayDetached, HelperRestorePlacement.Decide("W1", null));
        }
    }
}
