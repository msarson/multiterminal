using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiTerminal.Services
{
    /// <summary>Where MT has got to while it closes (<see cref="ClosingProgress"/>).</summary>
    internal enum ClosingStage
    {
        /// <summary>Started closing; the list of projects to save is not known yet.</summary>
        Preparing,

        /// <summary>Saving session memory, one project at a time.</summary>
        SavingProjects,

        /// <summary>The saves are over and the terminals are being stopped.</summary>
        StoppingTerminals,
    }

    /// <summary>
    /// What the closing window shows: the projects MT is still saving, each gone from the list as it
    /// finishes, and a line saying what MT is doing. Not thread-safe: the window calls it on the UI thread.
    /// </summary>
    internal sealed class ClosingProgress
    {
        private readonly List<(int Index, string Label)> _waiting = new();

        /// <summary>The stage MT has reached.</summary>
        internal ClosingStage Stage { get; private set; } = ClosingStage.Preparing;

        /// <summary>The projects still to finish, in the order they will be saved.</summary>
        internal IReadOnlyList<string> Waiting => _waiting.Select(row => row.Label).ToList();

        /// <summary>Whether skipping the rest of the wait still means anything.</summary>
        internal bool CanSkip => Stage != ClosingStage.StoppingTerminals;

        /// <summary>The line above the list.</summary>
        internal string Status => Stage switch
        {
            ClosingStage.Preparing => "Saving session state...",
            ClosingStage.SavingProjects when _waiting.Count == 1 => "Saving session memory for 1 project...",
            ClosingStage.SavingProjects when _waiting.Count > 1 => $"Saving session memory for {_waiting.Count} projects...",
            ClosingStage.SavingProjects => "Finishing up...",
            _ => "Stopping terminals...",
        };

        /// <summary>
        /// The saves about to run, one folder per save. Rows are told apart by position, so two
        /// saves of one folder (two Claude profiles) are two rows and each leaves on its own.
        /// Does nothing once the terminals are being stopped: a close that skipped the wait can
        /// overtake the save that reports here.
        /// </summary>
        internal void SetProjects(IEnumerable<string> folders)
        {
            if (Stage == ClosingStage.StoppingTerminals) return;
            _waiting.Clear();
            _waiting.AddRange((folders ?? Enumerable.Empty<string>()).Select((folder, index) => (index, ProjectLabel(folder))));
            Stage = ClosingStage.SavingProjects;
        }

        /// <summary>The save at <paramref name="index"/> in the list given to <see cref="SetProjects"/> is over.</summary>
        internal void MarkDone(int index) => _waiting.RemoveAll(row => row.Index == index);

        /// <summary>The saves are over, or were skipped, and the terminals are being stopped. Empties the list.</summary>
        internal void BeginStopping()
        {
            _waiting.Clear();
            Stage = ClosingStage.StoppingTerminals;
        }

        /// <summary>
        /// A folder's name for the list. A task worktree's own folder name is a ticket id, so it
        /// shows as its repository, with the id after it.
        /// </summary>
        internal static string ProjectLabel(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return "(unknown folder)";

            string trimmed = folder.TrimEnd('\\', '/');
            string name = Path.GetFileName(trimmed);
            if (string.IsNullOrEmpty(name)) return folder;

            const string worktrees = @"\.claude\worktrees\";
            int at = trimmed.Replace('/', '\\').IndexOf(worktrees, StringComparison.OrdinalIgnoreCase);
            return at > 0 ? $"{Path.GetFileName(trimmed[..at])} (worktree {name})" : name;
        }
    }
}
