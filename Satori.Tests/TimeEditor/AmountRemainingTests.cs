using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Shouldly;

namespace Satori.Tests.TimeEditor;

[TestClass]
public class AmountRemainingTests
{
    #region Arrange

    private const int TaskId = 5;
    private const int OtherTaskId = 6;
    private static readonly DateTimeOffset Begin = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static TimeEntry BuildEntry(int id, TimeSpan duration) =>
        new() { Id = id, ParentActivitySummary = null!, TotalTime = duration };

    private static WorkItem BuildTask(int id, TimeSpan remaining) => new()
    {
        Id = id, ProjectName = "Project", Url = "", ApiUrl = "", AssignedTo = Person.Empty,
        CreatedBy = Person.Empty, Type = WorkItemType.Task, State = ScrumState.InProgress, Tags = [],
        RemainingWork = remaining,
    };

    private static UnexportedTimeEntry BuildUnexported(int id, int workItemId, TimeSpan duration) =>
        new(id, workItemId, Begin, Begin + duration);

    private static TimeSpan Hours => TimeSpan.FromHours(1);

    #endregion Arrange

    [TestMethod]
    public async Task TogglingAnEntryUpdatesTheAmountRemaining()
    {
        //Arrange
        var first = BuildEntry(1, 1 * Hours);
        var second = BuildEntry(2, 2 * Hours);
        var workItem = BuildTask(TaskId, 10 * Hours);
        first.Task = workItem;
        var viewModel = WorkItemCommentViewModel.FromExisting(workItem, [first, second], []);

        //Act
        await viewModel.ToggleActiveAsync(second);

        //Assert
        viewModel.TimeRemaining.ShouldBe(7 * Hours);
    }

    [TestMethod]
    public void InitialAmountRemainingIgnoresEntriesOfOtherWorkItems()
    {
        //Arrange
        var mine = BuildEntry(1, 1 * Hours);
        var other = BuildEntry(2, 2 * Hours);
        var workItem = BuildTask(TaskId, 10 * Hours);
        mine.Task = workItem;
        other.Task = BuildTask(OtherTaskId, 10 * Hours);

        //Act
        var viewModel = WorkItemCommentViewModel.FromExisting(workItem, [mine, other], []);

        //Assert
        viewModel.TimeRemaining.ShouldBe(9 * Hours);
    }

    [TestMethod]
    public void UnexportedTimeOfTheSameWorkItemIsSubtracted()
    {
        //Arrange
        var entry = BuildEntry(1, 1 * Hours);
        var workItem = BuildTask(TaskId, 10 * Hours);
        entry.Task = workItem;
        UnexportedTimeEntry[] unexported =
        [
            BuildUnexported(100, TaskId, 0.5 * Hours),
            BuildUnexported(101, TaskId, 1.5 * Hours),
            BuildUnexported(102, OtherTaskId, 3 * Hours),
        ];

        //Act
        var viewModel = WorkItemCommentViewModel.FromExisting(workItem, [entry], unexported);

        //Assert
        viewModel.UnexportedTime.ShouldBe(2 * Hours);
        viewModel.TimeRemaining.ShouldBe(7 * Hours);
    }

    [TestMethod]
    public void UnexportedEntriesInTheDialogAreNotCountedTwice()
    {
        //Arrange
        var entry = BuildEntry(1, 1 * Hours);
        var workItem = BuildTask(TaskId, 10 * Hours);
        entry.Task = workItem;
        UnexportedTimeEntry[] unexported = [BuildUnexported(entry.Id, TaskId, 1 * Hours)];

        //Act
        var viewModel = WorkItemCommentViewModel.FromExisting(workItem, [entry], unexported);

        //Assert
        viewModel.UnexportedTime.ShouldBe(TimeSpan.Zero);
        viewModel.TimeRemaining.ShouldBe(9 * Hours);
    }

    [TestMethod]
    public void LateLoadedUnexportedTimeUpdatesTheAmountRemaining()
    {
        //Arrange
        var entry = BuildEntry(1, 1 * Hours);
        var workItem = BuildTask(TaskId, 10 * Hours);
        entry.Task = workItem;
        var viewModel = WorkItemCommentViewModel.FromExisting(workItem, [entry], []);

        //Act
        viewModel.SetUnexportedTime([BuildUnexported(100, TaskId, 2 * Hours)]);

        //Assert
        viewModel.TimeRemaining.ShouldBe(7 * Hours);
        viewModel.TimeRemainingInput.ShouldBe(7.0);
    }
}
