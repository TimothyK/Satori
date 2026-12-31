using Microsoft.VisualStudio.Threading;
using Satori.AppServices.Services.CommentParsing;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;

namespace Satori.Pages.Components.TimeEditor.ViewModels;

public class PullRequestCommentViewModel : CommentViewModel
{
    private PullRequestCommentViewModel(PullRequest? pullRequest, TimeEntry[] timeEntries,
        IEnumerable<TimeEntry> activeTimeEntries)
        : base(CommentType.PullRequest, null, timeEntries, activeTimeEntries)
    {
        PullRequest = pullRequest;
    }

    public static PullRequestCommentViewModel FromNew(TimeEntry[] timeEntries) => new(null, timeEntries, []);

    public static PullRequestCommentViewModel FromExisting(PullRequest pullRequest, TimeEntry[] timeEntries) =>
        new(pullRequest, timeEntries, timeEntries.Where(entry => entry.PullRequests.Any(pr => pr.Id == pullRequest.Id)));

    public PullRequest? PullRequest { get; private set; }
    public override string? KimaiDescription => PullRequest?.ToKimaiDescription();

    public Func<Task<bool>>? PullRequestActivatingAsync { get; set; }
    public event AsyncEventHandler? PullRequestActivatedAsync;

    public void SetPullRequest(PullRequest pullRequest)
    {
        PullRequest = pullRequest;
        OnHasChanged();
    }

    public override async Task ToggleActiveAsync(TimeEntry timeEntry)
    {
        if (PullRequest == null && (PullRequestActivatingAsync == null || !await PullRequestActivatingAsync() || PullRequest == null))
        {
            return;
        }

        await base.ToggleActiveAsync(timeEntry);
        if (IsActive[timeEntry] && PullRequestActivatedAsync != null)
        {
            await PullRequestActivatedAsync.InvokeAsync(this, EventArgs.Empty);
        }
    }
}
