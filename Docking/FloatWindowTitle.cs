#nullable enable
namespace MultiTerminal.Docking
{
    /// <summary>
    /// The title of a floating window that holds more than one pane. DockPanelSuite draws a floating
    /// window's tabs along the BOTTOM edge and offers no setting to move them (a pane's tab position
    /// follows its dock state, and the strip classes are internal), so the Owner took the second pane
    /// for a lost one. The title bar is where they look, so it says there are more and which one shows.
    /// A window with one pane keeps the library's title exactly.
    /// </summary>
    public static class FloatWindowTitle
    {
        /// <param name="libraryTitle">What the library would have shown.</param>
        /// <param name="showingTitle">The tab text of the pane showing, or null when unknown.</param>
        /// <param name="paneCount">How many panes (tabs) the whole window holds.</param>
        public static string Compose(string? libraryTitle, string? showingTitle, int paneCount)
        {
            if (paneCount <= 1)
            {
                // The one exception to "keeps the library title": a split window reduced to one pane
                // is retitled from the blank the library wrote while it was split.
                if (string.IsNullOrWhiteSpace(libraryTitle) && !string.IsNullOrWhiteSpace(showingTitle))
                    return showingTitle!;
                return libraryTitle ?? string.Empty;
            }

            // With several panes side by side the library blanks the title, so the showing pane's own
            // text is used; an empty one still gets the count, so the window is never untitled.
            var shown = string.IsNullOrWhiteSpace(showingTitle)
                ? (string.IsNullOrWhiteSpace(libraryTitle) ? "Panes" : libraryTitle!)
                : showingTitle!;
            return shown + " +" + (paneCount - 1) + " more";
        }
    }
}
