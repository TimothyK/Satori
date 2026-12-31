using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Satori.Pages.Components.TimeEditor.ViewModels;

namespace Satori.Pages.Components.TimeEditor;

public partial class EditPullRequest
{
    [Parameter] public required PullRequestCommentViewModel ViewModel { get; set; }

    private bool _disposed;
    private bool IsLoading { get; set; }

    protected override void OnParametersSet()
    {
        ViewModel.PullRequestActivatingAsync = ActivatingPullRequestAsync;
        base.OnParametersSet();
    }

    private async Task AddKeyUpAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Enter" || e.Code is "Enter" or "NumpadEnter")
        {
            await AddAsync();
        }
    }

    private async Task AddAsync()
    {
        if (ViewModel.PullRequest == null && !IsLoading)
        {
            await ViewModel.ToggleActiveAsync(ViewModel.TimeEntries.Last());
        }
    }

    private PositiveIntegerViewModel PullRequestInput { get; } = new();

    private async Task<bool> ActivatingPullRequestAsync()
    {
        if (IsLoading || !PullRequestInput.TryParse(out var id)) return false;

        PullRequestInput.ValidationErrorMessage = null;
        IsLoading = true;
        try
        {
            var pullRequest = await PullRequestService.GetPullRequestAsync(id);
            if (_disposed) return false;
            if (pullRequest.Id != id)
            {
                PullRequestInput.ValidationErrorMessage = "Pull Request not found";
                return false;
            }
            ViewModel.SetPullRequest(pullRequest);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound
                                             || ex.Message.Contains("TF401180", StringComparison.Ordinal))
        {
            if (!_disposed)
            {
                PullRequestInput.ValidationErrorMessage = "Pull Request not found";
            }
            return false;
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                PullRequestInput.ValidationErrorMessage = "Unable to load pull request. Check the ID and try again.";
                AlertService.BroadcastAlert(ex);
            }
            return false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        ViewModel.PullRequestActivatingAsync = null;
    }
}
