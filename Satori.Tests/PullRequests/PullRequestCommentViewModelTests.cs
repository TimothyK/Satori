using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Satori.AppServices.Services;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;
using Satori.AzureDevOps;
using Satori.Kimai;
using Satori.Pages.Components.TimeEditor;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;
using Shouldly;
using PullRequest = Satori.AppServices.ViewModels.PullRequests.PullRequest;

namespace Satori.Tests.PullRequests;

[TestClass]
public class PullRequestCommentViewModelTests
{
    private static PullRequest Pr(int id, string title = "Title") => new()
    {
        Id = id, Title = title, Project = "Project", RepositoryName = "Repo", Url = "",
        Status = Status.Open, CreatedBy = Person.Empty, Reviews = [], WorkItems = [], Labels = []
    };

    private static TimeEntry Entry(params PullRequest[] prs) => new()
    {
        ParentActivitySummary = null!, PullRequests = prs.ToList()
    };

    [TestMethod]
    public void ExistingMembershipUsesIdsAndCanonicalSharedModel()
    {
        var first = Entry(Pr(123, "Old title"));
        var second = Entry(Pr(123), Pr(456));
        var third = Entry(Pr(456));
        var vm = PullRequestCommentViewModel.FromExisting(Pr(123, "Current title"), [first, second, third]);

        vm.Type.ShouldBe(CommentTypeForPr());
        vm.IsActive[first].ShouldBe(SelectionActiveCssClass.Activated);
        vm.IsActive[second].ShouldBe(SelectionActiveCssClass.Activated);
        vm.IsActive[third].ShouldBe(SelectionActiveCssClass.Deactivated);
        vm.KimaiDescription.ShouldBe("PR#123 Project/Repo Current title");
        vm.Text = "!999 custom message";
        vm.KimaiDescription.ShouldBe("PR#123 Project/Repo Current title");
    }

    private static AppServices.Services.CommentParsing.CommentType CommentTypeForPr() =>
        AppServices.Services.CommentParsing.CommentType.PullRequest;

    [TestMethod]
    public async Task NewRowCannotActivateWithoutSuccessfulResolution()
    {
        var entry = Entry();
        var vm = PullRequestCommentViewModel.FromNew([entry]);
        await vm.ToggleActiveAsync(entry);
        vm.IsActive[entry].ShouldBe(SelectionActiveCssClass.Deactivated);
        vm.KimaiDescription.ShouldBeNull();
        vm.PullRequestActivatingAsync = () => Task.FromResult(false);
        await vm.ToggleActiveAsync(entry);
        vm.IsActive[entry].ShouldBe(SelectionActiveCssClass.Deactivated);
    }

    [TestMethod]
    public async Task MultiplePrSelectionsAndRemovalRemainIndependent()
    {
        var entry = Entry(Pr(123), Pr(456));
        var first = PullRequestCommentViewModel.FromExisting(Pr(123), [entry]);
        var second = PullRequestCommentViewModel.FromExisting(Pr(456), [entry]);
        await first.ToggleActiveAsync(entry);
        first.IsActive[entry].ShouldBe(SelectionActiveCssClass.ToBeDeleted);
        second.IsActive[entry].ShouldBe(SelectionActiveCssClass.Activated);
        await first.ToggleActiveAsync(entry);
        first.IsActive[entry].ShouldBe(SelectionActiveCssClass.Activated);
        entry.PullRequests.Count.ShouldBe(2);
    }

    [TestMethod]
    [DataRow("123", true)]
    [DataRow(" 123 ", true)]
    [DataRow("PR#123", false)]
    [DataRow("pr#123", false)]
    [DataRow("!123", false)]
    [DataRow("", false)]
    [DataRow("0", false)]
    [DataRow("-123", false)]
    [DataRow("+123", true)]
    [DataRow("PR#123 title", false)]
    [DataRow("123.0", false)]
    [DataRow("2147483648", false)]
    public void IdInputValidatesOnlySupportedPositiveIds(string input, bool valid)
    {
        var vm = PullRequestCommentViewModel.FromNew([Entry()]);
        using var editor = new TestEditor(vm);
        editor.Input.TextInput = input;
        editor.Input.TryParse(out var id).ShouldBe(valid);
        if (valid)
        {
            id.ShouldBe(123);
            editor.Input.ValidationErrorMessage.ShouldBeNull();
        }
        else
        {
            editor.Input.ValidationErrorMessage.ShouldNotBeNullOrEmpty();
        }
    }

    [TestMethod]
    [DataRow("123", 1)]
    [DataRow("!123", 0)]
    [DataRow("PR#123", 0)]
    [DataRow("invalid", 0)]
    public async Task EditorReportsLookupFailureWithoutActivatingOrChangingExistingPlaceholder(string input, int requests)
    {
        var server = new Mock<IAzureDevOpsServer>();
        server.Setup(s => s.GetPullRequestAsync(123)).ThrowsAsync(new InvalidOperationException("Not found"));
        var alerts = new Mock<IAlertService>();
        var service = new PullRequestService(server.Object, NullLoggerFactory.Instance, alerts.Object, Mock.Of<IKimaiServer>());
        var entry = Entry(Pr(456, "Placeholder"));
        var existing = PullRequestCommentViewModel.FromExisting(entry.PullRequests.Single(), [entry]);
        var added = PullRequestCommentViewModel.FromNew([entry]);
        using var editor = new TestEditor(added);
        editor.Input.TextInput = input;
        typeof(EditPullRequest).GetProperty("PullRequestService", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!.SetValue(editor, service);
        typeof(EditPullRequest).GetProperty("AlertService", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!.SetValue(editor, alerts.Object);
        editor.Attach();

        await added.ToggleActiveAsync(entry);

        added.PullRequest.ShouldBeNull();
        added.IsActive[entry].ShouldBe(SelectionActiveCssClass.Deactivated);
        editor.Input.ValidationErrorMessage.ShouldNotBeNullOrEmpty();
        existing.KimaiDescription.ShouldBe("PR#456 Project/Repo Placeholder");
        existing.IsActive[entry].ShouldBe(SelectionActiveCssClass.Activated);
        server.Verify(s => s.GetPullRequestAsync(123), Times.Exactly(requests));
        alerts.Verify(a => a.BroadcastAlert(It.IsAny<Exception>()), Times.Exactly(requests));
    }

    [TestMethod]
    public async Task EditorResolvesBeforeActivationAndDisposalDetachesHandler()
    {
        var dto = Builder.Builder<AzureDevOps.Models.PullRequest>.New().Build(int.MaxValue);
        dto.PullRequestId = 123;
        dto.Reviewers = [];
        dto.Status = Status.Open.ToApiValue();
        dto.CreatedBy.ImageUrl = "http://devops.test/avatar";
        dto.Url = "http://devops.test/Org/Project/_apis/git/repositories/Repo/pullRequests/123";
        var server = new Mock<IAzureDevOpsServer>();
        server.Setup(s => s.GetPullRequestAsync(123)).ReturnsAsync(dto);
        var service = new PullRequestService(server.Object, NullLoggerFactory.Instance, Mock.Of<IAlertService>(), Mock.Of<IKimaiServer>());
        var entry = Entry();
        var vm = PullRequestCommentViewModel.FromNew([entry]);
        using var editor = new TestEditor(vm);
        editor.Input.TextInput = "123";
        typeof(EditPullRequest).GetProperty("PullRequestService", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!.SetValue(editor, service);
        editor.Attach();
        vm.PullRequestActivatedAsync += (sender, e) =>
        {
            vm.PullRequest.ShouldNotBeNull();
            vm.PullRequest.Id.ShouldBe(123);
            return Task.CompletedTask;
        };

        await vm.ToggleActiveAsync(entry);

        vm.IsActive[entry].ShouldBe(SelectionActiveCssClass.Activated);
        vm.KimaiDescription.ShouldBe($"PR#123 {dto.Repository.Project.Name}/{dto.Repository.Name} {dto.Title}");
        editor.Input.ValidationErrorMessage.ShouldBeNull();
        server.Verify(s => s.GetPullRequestAsync(123), Times.Once);
        editor.Dispose();
        vm.PullRequestActivatingAsync.ShouldBeNull();
    }

    private sealed class TestEditor : EditPullRequest
    {
        [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
        public TestEditor(PullRequestCommentViewModel viewModel) => ViewModel = viewModel;
        public PositiveIntegerViewModel Input => (PositiveIntegerViewModel)typeof(EditPullRequest)
            .GetProperty("PullRequestInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(this)!;
        public void Attach() => OnParametersSet();
    }
}
