using Moq;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AzureDevOps;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;
using Satori.Tests.TestDoubles;
using Shouldly;

namespace Satori.Tests.TimeEditor;

[TestClass]
public class SummaryEditDialogTests
{
    #region Arrange

    private static ActivitySummary BuildActivity(DaySummary day, int projectId, int activityId)
    {
        var project = new ProjectSummary
        {
            ProjectId = projectId, ProjectName = "Project", CustomerName = "Customer",
            ParentDay = day, Activities = [], Url = new Uri("https://kimai.test"),
            IsActive = true, CustomerIsActive = true
        };
        var activity = new ActivitySummary
        {
            ActivityId = activityId, ActivityName = "Activity", ParentProjectSummary = project,
            TimeEntries = [], TaskSummaries = [], Url = new Uri("https://kimai.test"), IsActive = true
        };
        project.Activities = [activity];
        day.Projects = [.. day.Projects, project];
        return activity;
    }

    #endregion Arrange

    [TestMethod]
    public void DayDialogAcceptsMultipleProjectsAndExcludesExportedEntries()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        const int otherProjectId = 30;
        const int otherActivityId = 40;
        var period = PeriodSummary.CreateEmpty();
        var day = new DaySummary { ParentPeriod = period, Projects = [], Url = new Uri("https://kimai.test") };
        period.Days.Add(day);
        var firstActivity = BuildActivity(day, projectId, activityId);
        var secondActivity = BuildActivity(day, otherProjectId, otherActivityId);
        var first = new TimeEntry { Id = 1, ParentActivitySummary = firstActivity, Begin = DateTimeOffset.Now, OtherComments = "First" };
        var second = new TimeEntry { Id = 2, ParentActivitySummary = secondActivity, Begin = first.Begin.AddHours(1), OtherComments = "Second" };
        var exported = new TimeEntry { Id = 3, ParentActivitySummary = firstActivity };
        typeof(TimeEntry).GetProperty(nameof(TimeEntry.Exported))!.SetValue(exported, true);
        firstActivity.TimeEntries = [first, exported];
        secondActivity.TimeEntries = [second];
        var dialog = TestEditTimeDialog.Create(new Mock<IAzureDevOpsServer>(), new Mock<IAlertService>(), day.TimeEntries.ToArray());

        //Act
        dialog.Initialize();

        //Assert
        dialog.TimeEntries.ShouldBe(new[] { first, second });
        dialog.Comments.Count.ShouldBe(2);
        dialog.Comments.Single(comment => comment.Text == "First").IsActive[first].ShouldBe(SelectionActiveCssClass.Activated);
        dialog.Comments.Single(comment => comment.Text == "Second").IsActive[second].ShouldBe(SelectionActiveCssClass.Activated);
    }

    [TestMethod]
    public void MultipleInitialActivitiesRemainIndependentlyAssigned()
    {
        //Arrange
        const int projectId = 10;
        const int activityId = 20;
        const int otherProjectId = 30;
        const int otherActivityId = 40;
        var day = new DaySummary { ParentPeriod = PeriodSummary.CreateEmpty(), Projects = [], Url = new Uri("https://kimai.test") };
        var first = new TimeEntry { Id = 1, ParentActivitySummary = BuildActivity(day, projectId, activityId) };
        var second = new TimeEntry { Id = 2, ParentActivitySummary = BuildActivity(day, otherProjectId, otherActivityId) };

        //Act
        var assignments = new ActivityAssignments([first, second]);
        var updates = assignments.BuildUpdates();

        //Assert
        assignments.Rows.Count.ShouldBe(2);
        updates[first.Id].OfType<Satori.Kimai.Models.ProjectUpdater>().Single().Value.ShouldBe(projectId);
        updates[first.Id].OfType<Satori.Kimai.Models.ActivityUpdater>().Single().Value.ShouldBe(activityId);
        updates[second.Id].OfType<Satori.Kimai.Models.ProjectUpdater>().Single().Value.ShouldBe(otherProjectId);
        updates[second.Id].OfType<Satori.Kimai.Models.ActivityUpdater>().Single().Value.ShouldBe(otherActivityId);
    }
}
