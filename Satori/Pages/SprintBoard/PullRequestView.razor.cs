using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Satori.AppServices.ViewModels.PullRequests;

namespace Satori.Pages.SprintBoard;

public partial class PullRequestView
{
    [Parameter]
    public required PullRequest PullRequest { get; set; }

    private async Task OpenPullRequestAsync(PullRequest pullRequest)
    {
        if (string.IsNullOrEmpty(pullRequest.Url))
        {
            return;
        }

        try
        {
            await JsRuntime.InvokeVoidAsync("open", pullRequest.Url, "_blank");
        }
        catch (Exception ex)
        {
            AlertService.BroadcastAlert(ex);
        }
    }
}