using Builder;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Satori.AppServices.Services;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.AzureDevOps;
using Satori.Kimai;
using Satori.Pages.StandUp.Components;
using Satori.Pages.StandUp.Components.ViewModels;
using Satori.Tests.TestDoubles;
using Shouldly;
using System.Reflection;
using PullRequest = Satori.AppServices.ViewModels.PullRequests.PullRequest;
using PullRequestDto = Satori.AzureDevOps.Models.PullRequest;

namespace Satori.Tests.PullRequests;

[TestClass]
public class LinkedPullRequestMenuTests
{
    #region Arrange

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static WorkItemBuilder BuildWorkItem(int id) => new(id);

    private sealed class WorkItemBuilder(int id)
    {
        private readonly List<PullRequest> _pullRequests = [];

        public WorkItemBuilder AddPrs(params int[] prIds)
        {
            _pullRequests.AddRange(prIds.Select(BuildPr));
            return this;
        }

        public WorkItem Build() => new()
        {
            Id = id, ProjectName = "Project", Url = "", ApiUrl = "", AssignedTo = Person.Empty,
            CreatedBy = Person.Empty, Type = WorkItemType.Task, State = ScrumState.ToDo, Tags = [],
            PullRequests = _pullRequests.ToList()
        };

        public static implicit operator WorkItem(WorkItemBuilder builder) => builder.Build();
    }

    private static PullRequest BuildPr(int id) => new()
    {
        Id = id, Title = "Placeholder", Project = "Project", RepositoryName = "Repo", Url = "",
        Status = Status.Open, CreatedBy = Person.Empty, Reviews = [], WorkItems = [], Labels = []
    };

    private static PullRequestDto BuildPrDto(int id, Status status)
    {
        var dto = Builder<PullRequestDto>.New().Build(int.MaxValue);
        dto.PullRequestId = id;
        dto.Reviewers = [];
        dto.Status = status.ToApiValue();
        dto.IsDraft = status == Status.Draft;
        dto.CreatedBy.ImageUrl = "http://devops.test/avatar";
        dto.Url = $"http://devops.test/Org/Project/_apis/git/repositories/Repo/pullRequests/{id}";
        return dto;
    }

    private static TestEditStandUpDialog BuildDialog(Mock<IAzureDevOpsServer> server, Mock<IAlertService> alerts,
        params WorkItem[] items)
    {
        var entry = new TimeEntry { ParentActivitySummary = null! };
        var comments = items.Select(CommentViewModel (item) => WorkItemCommentViewModel.FromExisting(
            item, [entry], PeriodSummary.CreateEmpty()))
            .ToList();
        var dialog = new TestEditStandUpDialog([entry]);
        SetPrivateProperty(dialog, "Comments", comments);
        SetPrivateProperty(dialog, "PullRequestService", new PullRequestService(server.Object, NullLoggerFactory.Instance,
            alerts.Object, Mock.Of<IKimaiServer>()));
        SetPrivateProperty(dialog, "AlertService", alerts.Object);
        SetPrivateProperty(dialog, "Logger", NullLogger<EditStandUpDialog>.Instance);
        return dialog;
    }

    private static void SetPrivateProperty(EditStandUpDialog dialog, string name, object value) =>
        typeof(EditStandUpDialog).GetProperty(name, PrivateInstance)!.SetValue(dialog, value);

    private static List<CommentViewModel> GetComments(EditStandUpDialog dialog) =>
        (List<CommentViewModel>)typeof(EditStandUpDialog).GetProperty("Comments", PrivateInstance)!
            .GetValue(dialog)!;

    #endregion Arrange

    #region Act

    private static async Task<PullRequest[]> LoadLinkedPullRequestsAsync(EditStandUpDialog dialog)
    {
        var task = (Task)typeof(EditStandUpDialog).GetMethod("LoadLinkedPullRequestsAsync", PrivateInstance)!
            .Invoke(dialog, null)!;
        await task;
        return (PullRequest[])typeof(EditStandUpDialog).GetProperty("LinkedPullRequests", PrivateInstance)!
            .GetValue(dialog)!;
    }

    #endregion Act

    [TestMethod]
    public async Task LoadsDistinctTaskAndParentLinksIncludingDraftAndExcludesAbandoned()
    {
        //Arrange
        var server = new Mock<IAzureDevOpsServer>();
        var alerts = new Mock<IAlertService>();
        var open = BuildPrDto(1, Status.Open);
        var complete = BuildPrDto(2, Status.Complete);
        server.Setup(s => s.GetPullRequestAsync(1)).ReturnsAsync(open);
        server.Setup(s => s.GetPullRequestAsync(2)).ReturnsAsync(complete);
        server.Setup(s => s.GetTagsOfMergeAsync(complete)).ReturnsAsync([]);
        server.Setup(s => s.GetPullRequestAsync(3)).ReturnsAsync(BuildPrDto(3, Status.Abandoned));
        server.Setup(s => s.GetPullRequestAsync(4)).ReturnsAsync(BuildPrDto(4, Status.Draft));
        WorkItem parent = BuildWorkItem(10).AddPrs(1, 2, 3, 4);
        WorkItem first = BuildWorkItem(11).AddPrs(1);
        WorkItem second = BuildWorkItem(12).AddPrs(1, 2);
        first.Parent = second.Parent = parent;
        var dialog = BuildDialog(server, alerts, first, second);

        //Act
        var menus = await LoadLinkedPullRequestsAsync(dialog);

        //Assert
        menus.Select(pr => pr.Id).ShouldBe([1, 2, 4]);
        menus[0].ToKimaiDescription().ShouldBe($"PR#1 {open.Repository.Project.Name}/{open.Repository.Name} {open.Title}");
        menus[0].CreatedBy.AvatarUrl.ShouldBe(new Uri(open.CreatedBy.ImageUrl!));
        menus[1].Status.ShouldBe(Status.Complete);
        menus[2].Status.ShouldBe(Status.Draft);
        foreach (var id in new[] { 1, 2, 3, 4 })
        {
            server.Verify(s => s.GetPullRequestAsync(id), Times.Once);
        }
        alerts.Verify(a => a.BroadcastAlert(It.IsAny<Exception>()), Times.Never);
    }

    [TestMethod]
    public async Task RefreshUsesChangedWorkItemAndRemovesOldChoices()
    {
        var server = new Mock<IAzureDevOpsServer>();
        server.Setup(s => s.GetPullRequestAsync(1)).ReturnsAsync(BuildPrDto(1, Status.Open));
        server.Setup(s => s.GetPullRequestAsync(2)).ReturnsAsync(BuildPrDto(2, Status.Open));
        var dialog = BuildDialog(server, new Mock<IAlertService>(), BuildWorkItem(10).AddPrs(1));

        var menusBefore = await LoadLinkedPullRequestsAsync(dialog);
        menusBefore.Select(pr => pr.Id).ShouldBe([1]);

        var workItemComment = GetComments(dialog).Cast<WorkItemCommentViewModel>().Single();
        workItemComment.SetWorkItem(BuildWorkItem(11).AddPrs(2));

        //Act
        var menusAfter = await LoadLinkedPullRequestsAsync(dialog);

        //Assert
        menusAfter.Select(pr => pr.Id).ShouldBe([2]);
        server.Verify(s => s.GetPullRequestAsync(1), Times.Once);
        server.Verify(s => s.GetPullRequestAsync(2), Times.Once);
    }

    [TestMethod]
    public async Task FailedLookupIsReportedWithoutHidingOtherChoices()
    {
        //Arrange
        var server = new Mock<IAzureDevOpsServer>();
        var alerts = new Mock<IAlertService>();
        var failure = new InvalidOperationException("Lookup failed");
        server.Setup(s => s.GetPullRequestAsync(1)).ThrowsAsync(failure);
        server.Setup(s => s.GetPullRequestAsync(2)).ReturnsAsync(BuildPrDto(2, Status.Open));
        var dialog = BuildDialog(server, alerts, BuildWorkItem(10).AddPrs(1, 2));

        //Act
        var menus = await LoadLinkedPullRequestsAsync(dialog);

        //Assert
        menus.Select(pr => pr.Id).ShouldBe([2]);
        alerts.Verify(a => a.BroadcastAlert(failure), Times.Once);
    }
}
