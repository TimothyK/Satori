using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Kimai.Models;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Shouldly;
using TimeEntry = Satori.AppServices.ViewModels.DailyStandUps.TimeEntry;

namespace Satori.Tests.TimeEditor;

[TestClass]
public class ActivityAssignmentsTests
{
    #region Arrange

    private static ActivitySummary BuildActivitySummary(int projectId, int activityId) => new()
    {
        ActivityId = activityId, ActivityName = "Activity", TimeEntries = [], TaskSummaries = [],
        Url = new Uri("https://kimai.test"),
        ParentProjectSummary = new ProjectSummary
        {
            ProjectId = projectId, ProjectName = "Project", CustomerName = "Customer",
            ParentDay = null!, Activities = [], Url = new Uri("https://kimai.test")
        }
    };

    private static TimeEntry BuildEntry(int id, ActivitySummary summary) => new() { Id = id, ParentActivitySummary = summary };

    #endregion Arrange


    [TestMethod]
    public void InitialRowIsAssignedToAllEntries()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        var summary = BuildActivitySummary(projectId, activityId);
        var entries = new[] { BuildEntry(1, summary), BuildEntry(2, summary) };

        //Act
        var assignments = new ActivityAssignments(entries);

        //Assert
        assignments.Rows.Count.ShouldBe(1);
        assignments.Rows[0].ProjectId.ShouldBe(projectId);
        assignments.Rows[0].ActivityId.ShouldBe(activityId);
        foreach (var entry in entries)
            ((bool)assignments.Rows[0].IsActive[entry]).ShouldBeTrue();
    }

    [TestMethod]
    public void AddedRowStartsUnassignedAndActivationIsExclusivePerEntry()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        var summary = BuildActivitySummary(projectId, activityId);
        var entries = new[] { BuildEntry(1, summary), BuildEntry(2, summary) };
        var assignments = new ActivityAssignments(entries);

        //Act
        assignments.Add();
        var added = assignments.Rows[1];
        ((bool)added.IsActive[entries[0]]).ShouldBeFalse();
        assignments.Toggle(added, entries[0]);

        //Assert
        added.InitialActivity.ShouldBeNull();
        ((bool)added.IsActive[entries[0]]).ShouldBeTrue();
        ((bool)assignments.Rows[0].IsActive[entries[0]]).ShouldBeFalse();
        ((bool)assignments.Rows[0].IsActive[entries[1]]).ShouldBeTrue();
        ((bool)added.IsActive[entries[1]]).ShouldBeFalse();
    }

    [TestMethod]
    public void SavesDifferentProjectAndActivityForEachEntry()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        const int addedProjectId = 30;
        const int addedActivityId = 40;
        var summary = BuildActivitySummary(projectId, activityId);
        var entries = new[] { BuildEntry(1, summary), BuildEntry(2, summary) };
        var assignments = new ActivityAssignments(entries);
        assignments.Add();
        var added = assignments.Rows[1];
        added.ProjectId = addedProjectId;
        added.ActivityId = addedActivityId;
        assignments.Toggle(added, entries[1]);

        //Act
        var updates = assignments.BuildUpdates();

        //Assert
        updates[1].OfType<ProjectUpdater>().Single().Value.ShouldBe(projectId);
        updates[1].OfType<ActivityUpdater>().Single().Value.ShouldBe(activityId);
        updates[2].OfType<ProjectUpdater>().Single().Value.ShouldBe(addedProjectId);
        updates[2].OfType<ActivityUpdater>().Single().Value.ShouldBe(addedActivityId);
        foreach (var entry in entries)
        {
            updates[entry.Id].Length.ShouldBe(2);
            updates[entry.Id].OfType<DescriptionUpdater>().ShouldBeEmpty();
        }
    }

    [TestMethod]
    public void UnassignedEntryHasNoActivityUpdates()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        var entry = BuildEntry(1, BuildActivitySummary(projectId, activityId));
        var assignments = new ActivityAssignments([entry]);
        assignments.Toggle(assignments.Rows[0], entry);
        assignments.Add();

        //Act
        var updates = assignments.BuildUpdates();

        //Assert
        updates[1].ShouldBeEmpty();
    }

    [TestMethod]
    public void AssignedIncompleteRowPreventsSave()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        var entry = BuildEntry(1, BuildActivitySummary(projectId, activityId));
        var assignments = new ActivityAssignments([entry]);
        assignments.Add();
        assignments.Toggle(assignments.Rows[1], entry);

        //Act
        var exception = Should.Throw<InvalidOperationException>(assignments.BuildUpdates);

        //Assert
        exception.Message.ShouldContain("Select a project and activity");
    }

    [TestMethod]
    public void RebuildingAssignmentsDiscardsUnsavedChanges()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        var entry = BuildEntry(1, BuildActivitySummary(projectId, activityId));
        var assignments = new ActivityAssignments([entry]);
        assignments.Rows[0].ActivityId = 99;
        assignments.Add();

        //Act
        var reset = new ActivityAssignments([entry]);

        //Assert
        reset.Rows.Count.ShouldBe(1);
        reset.Rows[0].ActivityId.ShouldBe(activityId);
        ((bool)reset.Rows[0].IsActive[entry]).ShouldBeTrue();
    }
}
