using MultiTerminal.Services;

namespace MultiTerminal.Tests
{
    public class ClosingProgressTests
    {
        [Fact]
        public void Each_project_leaves_the_list_when_its_own_save_is_over()
        {
            var progress = new ClosingProgress();
            progress.SetProjects(new[] { @"F:\github\one", @"F:\github\two", @"F:\github\three" });

            progress.MarkDone(0);
            progress.MarkDone(2);

            Assert.Equal(new[] { "two" }, progress.Waiting);
            Assert.Equal("Saving session memory for 1 project...", progress.Status);
        }

        [Fact]
        public void Two_saves_of_one_folder_are_two_rows_that_leave_separately()
        {
            var progress = new ClosingProgress();
            progress.SetProjects(new[] { @"F:\github\same", @"F:\github\same" });

            progress.MarkDone(0);

            Assert.Equal(new[] { "same" }, progress.Waiting);
        }

        [Fact]
        public void The_status_line_follows_the_stages()
        {
            var progress = new ClosingProgress();
            Assert.Equal("Saving session state...", progress.Status);

            progress.SetProjects(new[] { @"F:\github\one" });
            Assert.Equal("Saving session memory for 1 project...", progress.Status);

            progress.MarkDone(0);
            Assert.Equal("Finishing up...", progress.Status);

            progress.BeginStopping();
            Assert.Equal("Stopping terminals...", progress.Status);
        }

        [Fact]
        public void Skipping_the_wait_empties_the_list_and_a_late_report_cannot_bring_it_back()
        {
            var progress = new ClosingProgress();
            Assert.True(progress.CanSkip);
            progress.SetProjects(new[] { @"F:\github\one", @"F:\github\two" });

            progress.BeginStopping();
            progress.MarkDone(0);
            progress.SetProjects(new[] { @"F:\github\late" });

            Assert.Empty(progress.Waiting);
            Assert.Equal(ClosingStage.StoppingTerminals, progress.Stage);
            Assert.False(progress.CanSkip);
        }

        [Theory]
        [InlineData(@"F:\github\clarionclone", "clarionclone")]
        [InlineData(@"F:\github\clarionclone\", "clarionclone")]
        [InlineData("F:/github/clarionclone", "clarionclone")]
        [InlineData(@"F:\github\MultiTerminal\.claude\worktrees\ae3a4474", "MultiTerminal (worktree ae3a4474)")]
        [InlineData("F:/github/MultiTerminal/.claude/worktrees/ae3a4474", "MultiTerminal (worktree ae3a4474)")]
        [InlineData("", "(unknown folder)")]
        [InlineData(null, "(unknown folder)")]
        [InlineData(@"F:\", @"F:\")]
        public void A_folder_is_labelled_by_its_project(string folder, string expected)
        {
            Assert.Equal(expected, ClosingProgress.ProjectLabel(folder));
        }
    }
}
