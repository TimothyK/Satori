using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Satori.AppServices.Services;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.AzureDevOps;
using Satori.AzureDevOps.Models;
using Satori.Kimai;
using Satori.Pages.StandUp.Components;
using Satori.Pages.StandUp.Components.ViewModels;
using Satori.Tests.TestDoubles;
using Shouldly;
using System.Reflection;
using PullRequest = Satori.AppServices.ViewModels.PullRequests.PullRequest;
using WorkItem = Satori.AppServices.ViewModels.WorkItems.WorkItem;

namespace Satori.Tests.PullRequests;

[TestClass]
public class LinkedWorkItemMenuTests
{
    #region Arrange

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Person CurrentUser = Person.Anyone;

    private static WorkItem BuildWorkItem(int id, WorkItemType type, Person? assignedTo = null,
        string? iteration = "Project\\Sprint", ScrumState? state = null, WorkItem? parent = null) => new()
    {
        Id = id, Title = $"Item {id}", ProjectName = "Project", Url = "", ApiUrl = "", Tags = [],
        CreatedBy = Person.Empty, AssignedTo = assignedTo ?? CurrentUser, Type = type,
        State = state ?? ScrumState.ToDo, IterationPath = iteration, Parent = parent
    };

    private static PullRequest BuildPr(int id) => new()
    {
        Id = id, Title = "Title", Project = "Project", RepositoryName = "Repo", Url = "",
        CreatedBy = Person.Empty, Status = Status.Open, Reviews = [], WorkItems = [], Labels = []
    };

    private static TestEditStandUpDialog BuildDialog(Mock<IAzureDevOpsServer> server, Mock<IAlertService> alerts,
        params PullRequest[] pullRequests)
    {
        var entry = new TimeEntry { ParentActivitySummary = null! };
        var dialog = new TestEditStandUpDialog([entry]);
        var kimai = Mock.Of<IKimaiServer>();
        SetPrivateProperty(dialog, "Comments", pullRequests.Select(pr => (CommentViewModel)
            PullRequestCommentViewModel.FromExisting(pr, [entry])).ToList());
        SetPrivateProperty(dialog, "PullRequestService", new PullRequestService(server.Object, NullLoggerFactory.Instance,
            alerts.Object, kimai));
        var userService = new UserService(server.Object, kimai, alerts.Object);
        SetPrivateProperty(dialog, "UserService", userService);
        SetPrivateProperty(dialog, "StandUpService", new StandUpService(kimai, server.Object, userService,
            Mock.Of<IDailyActivityExporter>(), Mock.Of<ITaskAdjustmentExporter>(), NullLoggerFactory.Instance, alerts.Object));
        SetPrivateProperty(dialog, "AlertService", alerts.Object);
        SetPrivateProperty(dialog, "Logger", NullLogger<EditStandUpDialog>.Instance);
        return dialog;
    }

    private static void SetPrivateProperty(EditStandUpDialog dialog, string name, object value) =>
        typeof(EditStandUpDialog).GetProperty(name, PrivateInstance)!.SetValue(dialog, value);

    #endregion Arrange

    #region Act

    private static WorkItem[] GetChoices(params WorkItem[] linkedWorkItems) =>
        (WorkItem[])typeof(EditStandUpDialog).GetMethod("GetLinkedWorkItemChoices", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [linkedWorkItems, CurrentUser])!;

    private static List<CommentViewModel> GetComments(EditStandUpDialog dialog) =>
        (List<CommentViewModel>)typeof(EditStandUpDialog).GetProperty("Comments", PrivateInstance)!.GetValue(dialog)!;

    private static async Task<WorkItem[]> LoadLinkedWorkItemsAsync(EditStandUpDialog dialog)
    {
        await (Task)typeof(EditStandUpDialog).GetMethod("LoadLinkedWorkItemsAsync", PrivateInstance)!.Invoke(dialog, null)!;
        return (WorkItem[])typeof(EditStandUpDialog).GetProperty("LinkedWorkItems", PrivateInstance)!.GetValue(dialog)!;
    }

    #endregion Act

    [TestMethod]
    public void IncludesBoardTypesAndCurrentUserCurrentSprintChildrenIncludingDone()
    {
        //Arrange
        var pbi = BuildWorkItem(1, WorkItemType.ProductBacklogItem);
        var bug = BuildWorkItem(2, WorkItemType.Bug);
        var impediment = BuildWorkItem(3, WorkItemType.Impediment);
        var task = BuildWorkItem(4, WorkItemType.Task, parent: pbi);
        var doneTask = BuildWorkItem(5, WorkItemType.Task, state: ScrumState.Done, parent: pbi);
        pbi.Children.AddRange([task, doneTask]);

        //Act
        var choices = GetChoices(pbi, bug, impediment);

        //Assert
        choices.Select(wi => wi.Id).ShouldBe([1, 2, 3, 4, 5]);
        choices.Last().State.ShouldBe(ScrumState.Done);
        choices.Last().ToKimaiDescription().ShouldBe("D#1 Item 1 » D#5 Item 5");
    }

    [TestMethod]
    public void ExcludesOtherUsersOldSprintsRemovedTasksAndNonBoardTypes()
    {
        //Arrange
        var bug = BuildWorkItem(1, WorkItemType.Bug);
        bug.Children.AddRange([
            BuildWorkItem(2, WorkItemType.Task, assignedTo: Person.Empty, parent: bug),
            BuildWorkItem(3, WorkItemType.Task, iteration: "Project\\PreviousSprint", state: ScrumState.Done, parent: bug),
            BuildWorkItem(4, WorkItemType.Task, state: ScrumState.Removed, parent: bug),
            BuildWorkItem(5, WorkItemType.Task, iteration: null, parent: bug)]);
        var feature = BuildWorkItem(6, WorkItemType.Feature);
        var epic = BuildWorkItem(7, WorkItemType.Epic);
        var removedImpediment = BuildWorkItem(8, WorkItemType.Impediment, state: ScrumState.Removed);

        //Act
        var choices = GetChoices(bug, feature, epic, removedImpediment);
        
        //Assert
        choices.Select(wi => wi.Id).ShouldBe([1]);
    }

    [TestMethod]
    public void IncludesDirectLinkedTasksOnlyWithMatchingParentSprintAndDeduplicates()
    {
        //Arrange
        var bug = BuildWorkItem(1, WorkItemType.Bug);
        var task = BuildWorkItem(2, WorkItemType.Task, parent: bug);
        bug.Children.Add(task);
        var oldTask = BuildWorkItem(3, WorkItemType.Task, iteration: "Project\\PreviousSprint", parent: bug);
        var orphan = BuildWorkItem(4, WorkItemType.Task);

        //Act
        var choices = GetChoices(bug, bug, task, task, oldTask, orphan);

        //Assert
        choices.Select(wi => wi.Id).ShouldBe([bug.Id, task.Id]);
    }

    [TestMethod]
    public async Task LoadsDistinctPrLinksAndRefreshesAfterPrReplacement()
    {
        //Arrange
        var server = new Mock<IAzureDevOpsServer>();
        var alerts = new Mock<IAlertService>();
        server.Setup(s => s.GetPullRequestWorkItemIdsAsync(It.Is<PullRequestId>(pr => pr.Id == 1)))
            .ReturnsAsync([new IdMap { Id = 10, Url = "" }]);
        server.Setup(s => s.GetPullRequestWorkItemIdsAsync(It.Is<PullRequestId>(pr => pr.Id == 2)))
            .ReturnsAsync([new IdMap { Id = 20, Url = "" }]);
        server.Setup(s => s.GetWorkItemsAsync(It.IsAny<int[]>())).ReturnsAsync((int[] ids) => ids.Select(id =>
            new AzureDevOps.Models.WorkItem
            {
                Id = id, Url = $"http://devops.test/Org/Project/_apis/wit/workItems/{id}",
                Fields = new WorkItemFields
                {
                    ProjectName = "Project", Title = $"Item {id}", WorkItemType = "Bug", State = "Done",
                    CreatedBy = new User { DisplayName = "Creator" },
                    SystemChangedBy = new User { DisplayName = "Creator" }
                }
            }).ToArray());
        var dialog = BuildDialog(server, alerts, BuildPr(1), BuildPr(1));

        var choicesBefore = await LoadLinkedWorkItemsAsync(dialog);
        foreach (var comment in GetComments(dialog).Cast<PullRequestCommentViewModel>())
        {
            comment.SetPullRequest(BuildPr(2));
        }

        //Act
        var choicesAfter = await LoadLinkedWorkItemsAsync(dialog);

        //Assert
        choicesBefore.Select(wi => wi.Id).ShouldBe([10]);
        choicesAfter.Select(wi => wi.Id).ShouldBe([20]);
        server.Verify(s => s.GetPullRequestWorkItemIdsAsync(It.Is<PullRequestId>(pr => pr.Id == 1)), Times.Once);
        alerts.Verify(a => a.BroadcastAlert(It.IsAny<Exception>()), Times.Never);
    }

    [TestMethod]
    public async Task ReportsFailedPrLinkLookupAndClearsOldChoices()
    {
        //Arrange
        var server = new Mock<IAzureDevOpsServer>();
        var alerts = new Mock<IAlertService>();
        var failure = new InvalidOperationException("Link lookup failed");
        server.Setup(s => s.GetPullRequestWorkItemIdsAsync(It.IsAny<PullRequestId>())).ThrowsAsync(failure);
        var dialog = BuildDialog(server, alerts, BuildPr(1));
        SetPrivateProperty(dialog, "LinkedWorkItems", new[] { BuildWorkItem(10, WorkItemType.Bug) });

        //Act
        var choices = await LoadLinkedWorkItemsAsync(dialog);

        //Assert
        choices.ShouldBeEmpty();
        alerts.Verify(a => a.BroadcastAlert(failure), Times.Once);
    }
}
