using Satori.AppServices.Services.CommentParsing;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Satori.Tests.TestDoubles;
using Shouldly;

namespace Satori.Tests.TimeEditor;

[TestClass]
public class RowOrderingTests
{
    [TestMethod]
    public void OrdersByFirstSelectedColumnThenActivityAndCommentType()
    {
        //Arrange
        var first = new TimeEntry { Id = 1, ParentActivitySummary = null! };
        var second = new TimeEntry { Id = 2, ParentActivitySummary = null! };
        var third = new TimeEntry { Id = 3, ParentActivitySummary = null! };
        var entries = new[] { first, second, third };
        var firstActivity = new ActivityViewModel(null, entries, [first, third]);
        var secondActivity = new ActivityViewModel(null, entries, [second]);
        var workItem = CommentViewModel.FromExisting(CommentType.WorkItem, "Work Item", entries, [second]);
        var pullRequest = CommentViewModel.FromExisting(CommentType.PullRequest, "PR", entries, [first]);
        var general = CommentViewModel.FromExisting(CommentType.Other, "General", entries, [first, second]);
        var accomplishment = CommentViewModel.FromExisting(CommentType.Accomplishment, "Done", entries, [third]);
        var unassigned = CommentViewModel.FromExisting(CommentType.Other, "Unassigned", entries, []);

        //Act
        var rows = TestEditTimeDialog.OrderRows(entries, [secondActivity, firstActivity],
            [unassigned, accomplishment, workItem, general, pullRequest]);

        //Assert
        rows.ShouldBe(new object[] { firstActivity, pullRequest, general, accomplishment, secondActivity, workItem, unassigned });
    }

    [TestMethod]
    public void PullsLaterColumnCommentsIntoTheirWorkItemGroup()
    {
        //Arrange
        var first = new TimeEntry { Id = 1, ParentActivitySummary = null! };
        var second = new TimeEntry { Id = 2, ParentActivitySummary = null! };
        var third = new TimeEntry { Id = 3, ParentActivitySummary = null! };
        var entries = new[] { first, second, third };
        var activity = new ActivityViewModel(null, entries, entries);
        var firstWorkItem = CommentViewModel.FromExisting(CommentType.WorkItem, "First work item", entries, [first, third]);
        var secondWorkItem = CommentViewModel.FromExisting(CommentType.WorkItem, "Second work item", entries, [second]);
        var laterComment = CommentViewModel.FromExisting(CommentType.Other, "Later comment", entries, [third]);
        var sharedComment = CommentViewModel.FromExisting(CommentType.PullRequest, "Shared PR", entries, [first, second]);
        var secondComment = CommentViewModel.FromExisting(CommentType.Other, "Second comment", entries, [second]);

        //Act
        var rows = TestEditTimeDialog.OrderRows(entries, [activity],
            [secondComment, laterComment, secondWorkItem, sharedComment, firstWorkItem]);

        //Assert
        rows.ShouldBe(new object[] { activity, firstWorkItem, sharedComment, laterComment, secondWorkItem, secondComment });
    }

    [TestMethod]
    public void KeepsOriginalOrderForRowsWithSameColumnAndType()
    {
        //Arrange
        var entry = new TimeEntry { Id = 1, ParentActivitySummary = null! };
        var first = CommentViewModel.FromExisting(CommentType.Other, "First", [entry], [entry]);
        var second = CommentViewModel.FromExisting(CommentType.Other, "Second", [entry], [entry]);

        //Act
        var rows = TestEditTimeDialog.OrderRows([entry], [], [first, second]);

        //Assert
        rows.ShouldBe(new object[] { first, second });
    }
}
