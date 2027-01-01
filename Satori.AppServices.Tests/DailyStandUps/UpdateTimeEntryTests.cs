using CodeMonkeyProjectiles.Linq;
using Flurl;
using Satori.AppServices.Tests.TestDoubles;
using Satori.AppServices.Tests.TestDoubles.AzureDevOps.Builders;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.WorkItems;
using Shouldly;
using Moq;
using Satori.Kimai.Models;
using KimaiTimeEntry = Satori.Kimai.Models.TimeEntry;

namespace Satori.AppServices.Tests.DailyStandUps;

[TestClass]
public class UpdateTimeEntryTests : DailyStandUpTests
{
    #region Helpers

    #region Arrange

    private AzureDevOpsDatabaseBuilder AzureDevOpsBuilder { get; }

    public UpdateTimeEntryTests()
    {
        AzureDevOpsBuilder = AzureDevOps.CreateBuilder();
    }

    private KimaiTimeEntry BuildTimeEntry() => BuildTimeEntry(RandomGenerator.PickOne(TestActivities));

    #endregion Arrange

    #region Act

    private async Task<PeriodSummary> UpdateDescriptionAsync(KimaiTimeEntry entry, string description)
    {
        //Arrange
        var day = DateOnly.FromDateTime(entry.Begin.DateTime);
        var period = await GetPeriodAsync(day, day);
        var originalDaySummary = period.Days.Single();
        var descriptionMap = new Dictionary<int, string>
        {
            { entry.Id, description }
        };

        //Act
        await Server.UpdateTimeEntryDescriptionAsync(period.Days.Single(), descriptionMap);

        //Assert
        period.Days.Single().ShouldNotBeSameAs(originalDaySummary); //The view model should be reloaded

        return period;
    }

    #endregion Act

    #endregion Helpers

    [TestMethod]
    public async Task ActivityAndDescriptionAreUpdatedForEveryEntryAndDayIsReloaded()
    {
        //Arrange
        var activity = TestActivities.First();
        var selectedActivity = TestActivities.First(a => a.Id != activity.Id && a.Project!.Id == activity.Project!.Id);
        var entries = new[] { BuildTimeEntry(activity), BuildTimeEntry(activity) };
        var period = await GetPeriodAsync(Today, Today);
        var originalDay = period.Days.Single();
        var updates = entries.ToDictionary(entry => entry.Id, entry => new KimaiFieldUpdater[]
        {
            new DescriptionUpdater($"Updated entry {entry.Id}"),
            new ActivityUpdater(selectedActivity.Id)
        });

        //Act
        await Server.UpdateTimeEntriesAsync(originalDay, updates);

        //Assert
        period.Days.Single().ShouldNotBeSameAs(originalDay);
        foreach (var entry in entries)
        {
            var description = $"Updated entry {entry.Id}";
            Kimai.Mock.Verify(server => server.UpdateTimeEntryAsync(entry.Id,
                It.Is<KimaiFieldUpdater[]>(fields => fields.Length == 2
                    && fields.OfType<DescriptionUpdater>().Single().Value == description
                    && fields.OfType<ActivityUpdater>().Single().Value == selectedActivity.Id)), Times.Once);
            var reloadedEntry = period.TimeEntries.Single(e => e.Id == entry.Id);
            reloadedEntry.OtherComments.ShouldBe(description);
            reloadedEntry.ParentActivitySummary.ActivityId.ShouldBe(selectedActivity.Id);
        }
    }

    [TestMethod]
    public async Task MovesEveryEntryToAnotherCustomersProjectAndReloadsDay()
    {
        //Arrange
        var activity = TestActivities.First();
        var selectedActivity = TestActivities.First(a => a.Project!.Customer.Id != activity.Project!.Customer.Id);
        var selectedProject = selectedActivity.Project!;
        var entries = new[] { BuildTimeEntry(activity), BuildTimeEntry(activity) };
        BuildTimeEntry(selectedActivity);
        var period = await GetPeriodAsync(Today, Today);
        var originalDay = period.Days.Single();
        var updates = entries.ToDictionary(entry => entry.Id, entry => new KimaiFieldUpdater[]
        {
            new DescriptionUpdater($"Moved entry {entry.Id}"),
            new ProjectUpdater(selectedProject.Id),
            new ActivityUpdater(selectedActivity.Id)
        });

        //Act
        await Server.UpdateTimeEntriesAsync(originalDay, updates);

        //Assert
        period.Days.Single().ShouldNotBeSameAs(originalDay);
        foreach (var entry in entries)
        {
            var description = $"Moved entry {entry.Id}";
            Kimai.Mock.Verify(server => server.UpdateTimeEntryAsync(entry.Id,
                It.Is<KimaiFieldUpdater[]>(fields => fields.Length == 3
                    && fields.OfType<DescriptionUpdater>().Single().Value == description
                    && fields.OfType<ProjectUpdater>().Single().Value == selectedProject.Id
                    && fields.OfType<ActivityUpdater>().Single().Value == selectedActivity.Id)), Times.Once);
            var reloadedEntry = period.TimeEntries.Single(e => e.Id == entry.Id);
            reloadedEntry.OtherComments.ShouldBe(description);
            reloadedEntry.ParentActivitySummary.ActivityId.ShouldBe(selectedActivity.Id);
            reloadedEntry.ParentActivitySummary.ParentProjectSummary.ProjectId.ShouldBe(selectedProject.Id);
            reloadedEntry.ParentActivitySummary.ParentProjectSummary.CustomerId.ShouldBe(selectedProject.Customer.Id);
        }
    }

    [TestMethod]
    public async Task FailedUpdateDoesNotReloadDay()
    {
        //Arrange
        var entries = new[] { BuildTimeEntry(), BuildTimeEntry() };
        var period = await GetPeriodAsync(Today, Today);
        var originalDay = period.Days.Single();
        var updates = entries.ToDictionary(entry => entry.Id, _ => new KimaiFieldUpdater[]
        {
            new DescriptionUpdater("Updated description"),
            new ActivityUpdater(TestActivities.First().Id)
        });
        Kimai.Mock.Setup(server => server.UpdateTimeEntryAsync(entries[1].Id, It.IsAny<KimaiFieldUpdater[]>()))
            .ThrowsAsync(new InvalidOperationException("Update failed"));
        Kimai.Mock.Invocations.Clear();

        //Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => Server.UpdateTimeEntriesAsync(originalDay, updates));

        //Assert
        exception.Message.ShouldBe("Update failed");
        period.Days.Single().ShouldBeSameAs(originalDay);
        Kimai.Mock.Verify(server => server.GetTimeSheetAsync(It.IsAny<TimeSheetFilter>()), Times.Never);
    }

    [TestMethod]
    public async Task ASmokeTest()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, "Drink Coffee");

        //Assert
        var entry = period.TimeEntries.Single();
        entry.OtherComments.ShouldBe("Drink Coffee");
    }

    [TestMethod]
    public async Task KimaiIsUpdated()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();

        //Act
        await UpdateDescriptionAsync(kimaiEntry, "Drink Coffee");

        //Assert
        var actual = Kimai.GetLastEntry(Today);
        actual.ShouldNotBeNull();
        actual.Description.ShouldBe("Drink Coffee");
    }

    [TestMethod]
    public async Task Accomplishment()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, "🏆Drink Coffee");

        //Assert
        var entry = period.TimeEntries.Single();
        entry.Accomplishments.ShouldBe("Drink Coffee");
    }
    
    [TestMethod]
    public async Task Task_WorkItemId()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();
        AzureDevOpsBuilder.BuildWorkItem(out var workItem);

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, $"D#{workItem.Id}");

        //Assert
        var entry = period.TimeEntries.Single();
        entry.Task.ShouldNotBeNull();
        entry.Task.Id.ShouldBe(workItem.Id);
    }
    
    [TestMethod]
    public async Task Task_WorkItemType()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();
        AzureDevOpsBuilder.BuildWorkItem(out var workItem);

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, $"D#{workItem.Id}");

        //Assert
        var entry = period.TimeEntries.Single();
        entry.Task.ShouldNotBeNull();
        entry.Task.Type.ShouldBe(WorkItemType.FromApiValue(workItem.Fields.WorkItemType));
    }
    
    [TestMethod]
    public async Task Task_ParentWorkItem()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();
        AzureDevOpsBuilder.BuildWorkItem(out var workItem).AddChild(out var task);

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, $"D#{workItem.Id} {workItem.Fields.Title} » D#{task.Id} {task.Fields.Title}");

        //Assert
        var entry = period.TimeEntries.Single();
        entry.Task.ShouldNotBeNull();
        entry.Task.Id.ShouldBe(task.Id);
        entry.Task.Type.ShouldBe(WorkItemType.FromApiValue(task.Fields.WorkItemType));
        entry.Task.Parent.ShouldNotBeNull();
        entry.Task.Parent.Id.ShouldBe(workItem.Id);
        entry.Task.Parent.Type.ShouldBe(WorkItemType.FromApiValue(workItem.Fields.WorkItemType));
    }
    
    [TestMethod]
    public async Task Url()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();
        AzureDevOpsBuilder.BuildWorkItem(out var workItem).AddChild(out var task);

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, $"D#{workItem.Id} {workItem.Fields.Title} » D#{task.Id} {task.Fields.Title}");

        //Assert
        var expected = Kimai.BaseUrl
            .AppendPathSegment(Kimai.CurrentUser.Language?.Replace("-", "_") ?? throw new InvalidOperationException())
            .AppendPathSegment("timesheet")
            .AppendQueryParam("daterange", $"{Today:O} - {Today:O}")
            .AppendQueryParam("state", 1)  //  & running
            .AppendQueryParam("billable", 0)
            .AppendQueryParam("exported", 1)
            .AppendQueryParam("orderBy", "begin")
            .AppendQueryParam("order", "DESC")
            .AppendQueryParam("searchTerm", string.Empty)
            .AppendQueryParam("performSearch", "performSearch")
            .ToUri();

        period.Days.Single().Url.ShouldBe(expected);
    }

    [TestMethod]
    public async Task Overlapping()
    {
        //Arrange
        var kimaiEntry = BuildTimeEntry();
        kimaiEntry.End.ShouldNotBeNull();

        BuildTimeEntry()
            .With(t => t.Begin = kimaiEntry.End.Value.AddMinutes(-3));

        //Act
        var period = await UpdateDescriptionAsync(kimaiEntry, "Drink Coffee");

        //Assert
        var entry = period.TimeEntries.First();
        entry.IsOverlapping.ShouldBeTrue();
        entry.CanExport.ShouldBeFalse();
        entry.Exported.ShouldBeFalse();

        var day = entry.ParentActivitySummary.ParentProjectSummary.ParentDay;
        day.CanExport.ShouldBeFalse();
        day.AllExported.ShouldBeFalse();

        day.ShouldBeSameAs(period.Days.Single());

        period.CanExport.ShouldBeFalse();
    }

}