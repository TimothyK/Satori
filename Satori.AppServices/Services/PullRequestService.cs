using Microsoft.Extensions.Logging;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.Services.Converters;
using Satori.AzureDevOps;
using Satori.AzureDevOps.Models;
using System.Collections.Concurrent;
using System.Diagnostics;
using Satori.Kimai;
using PullRequest = Satori.AppServices.ViewModels.PullRequests.PullRequest;
using PullRequestDto = Satori.AzureDevOps.Models.PullRequest;
using WorkItem = Satori.AppServices.ViewModels.WorkItems.WorkItem;


namespace Satori.AppServices.Services;

public class PullRequestService(
    IAzureDevOpsServer azureDevOpsServer,
    ILoggerFactory loggerFactory,
    IAlertService alertService,
    IKimaiServer kimai)
{
    private readonly IKimaiServer _kimai = kimai;

    private IAzureDevOpsServer AzureDevOpsServer { get; } = azureDevOpsServer;

    private ILogger<PullRequestService> Logger => loggerFactory.CreateLogger<PullRequestService>();

    public async Task<PullRequest> GetPullRequestAsync(int id)
    {
        var pullRequest = await AzureDevOpsServer.GetPullRequestAsync(id);
        var viewModel = pullRequest.ToViewModel();
        if (viewModel.Status == ViewModels.PullRequests.Status.Complete)
        {
            try
            {
                var tags = await AzureDevOpsServer.GetTagsOfMergeAsync(pullRequest);
                viewModel.VersionTags = tags.Select(tag => tag.Name).ToArray();
            }
            catch (System.Security.SecurityException exception)
            {
                Logger.LogWarning(exception, "Failed to load version tags of completed PR {PullRequestId}", id);
                alertService.BroadcastAlert("Version tags of completed PRs is not available unless Full Control is granted to the Azure DevOps Personal Access Token");
            }
        }
        return viewModel;
    }

    public async Task<IEnumerable<PullRequest>> GetPullRequestsAsync()
    {
        var stopWatch = Stopwatch.StartNew();
        PullRequestDto[] pullRequests = [];
        try
        {
            pullRequests = await AzureDevOpsServer.GetPullRequestsAsync();
        }
        catch (Exception ex)
        {
            alertService.BroadcastAlert(ex);
            Logger.LogError(ex, "Failed to get pull requests");
        }
        Logger.LogDebug("Got {PullRequestCount} pull requests in {ElapsedMilliseconds}ms", pullRequests.Length, stopWatch.ElapsedMilliseconds);

        var viewModels = pullRequests.Select(PullRequestExtensions.ToViewModel).ToArray();

        return viewModels;
    }

    public async Task<PullRequest[]> AddWorkItemsToPullRequestsAsync(PullRequest[] pullRequests)
    {
        if (pullRequests.Length == 0)
        {
            return pullRequests;
        }

        var stopWatch = Stopwatch.StartNew();
        var workItemMap = await GetWorkItemMap(pullRequests.Select(x => (PullRequestId)x));
        Logger.LogDebug("WorkItem Map loaded in {ElapsedMilliseconds}ms", stopWatch.ElapsedMilliseconds);

        var workItemIds = workItemMap.SelectMany(kvp => kvp.Value).Distinct().ToArray();
        var workItems = await GetWorkItemsAsync(workItemIds);

        foreach (var pr in pullRequests)
        {
            if (workItemMap.TryGetValue(pr.Id, out var ids))
            {
                pr.WorkItems = ids.Select(workItemId => workItems[workItemId]).ToList();
            }
        }

        return pullRequests;
    }

    private async Task<Dictionary<int, List<int>>> GetWorkItemMap(IEnumerable<PullRequestId> pullRequestIds)
    {
        var pullRequestWorkItemMappings = new ConcurrentBag<(int pullRequestId, int workItemId)>();
        var options = new ParallelOptions() { MaxDegreeOfParallelism = 8 };
        await Parallel.ForEachAsync(pullRequestIds, options, async (prId, token) =>
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            var idMap = await AzureDevOpsServer.GetPullRequestWorkItemIdsAsync(prId);
            foreach (var workItemId in idMap.Select(map => map.Id))
            {
                pullRequestWorkItemMappings.Add((prId.Id, workItemId));
            }
        });

        return pullRequestWorkItemMappings
            .GroupBy(map => map.pullRequestId)
            .ToDictionary(g => g.Key, g => g.Select(map => map.workItemId).ToList());
    }

    private async Task<Dictionary<int, WorkItem>> GetWorkItemsAsync(int[] workItemIds)
    {
        var stopWatch = Stopwatch.StartNew();

        var viewModels = await AzureDevOpsServer.GetWorkItemsAsync(workItemIds, _kimai);
        var workItems = viewModels.ToDictionary(workItem => workItem.Id, workItem => workItem);

        Logger.LogDebug("Got {WorkItemCount} work items in {ElapsedMilliseconds}ms", workItems.Count, stopWatch.ElapsedMilliseconds);
        return workItems;
    }
}