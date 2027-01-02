using System.Text;
using CodeMonkeyProjectiles.Linq;
using Microsoft.AspNetCore.Components;
using Satori.AppServices.Services.CommentParsing;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.Abstractions;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.Kimai.Models;
using Satori.Pages.Components.TimeEditor.ViewModels;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;
using Satori.Utilities;
using TimeEntry = Satori.AppServices.ViewModels.DailyStandUps.TimeEntry;

namespace Satori.Pages.Components.TimeEditor;

public partial class EditTimeDialog
{
    [Parameter]
    public required TimeEntry[] TimeEntries { get; set; }

    private DaySummary Day { get; set; } = null!;
    private UnexportedTimeEntry[] _unexportedTime = [];

    protected List<CommentViewModel> Comments { get; set; } = null!;
    private ActivityAssignments ActivityAssignments { get; set; } = null!;
    private ITimeEditorRow[] _initialRows = [];

    private IEnumerable<ITimeEditorRow> GetRows() => _initialRows.Concat(
        ActivityAssignments.Rows.Cast<ITimeEditorRow>().Concat(Comments).Except(_initialRows));

    protected static ITimeEditorRow[] OrderRows(TimeEntry[] entries, IEnumerable<ActivityViewModel> activities,
        IEnumerable<CommentViewModel> comments)
    {
        var orderedRows = activities.Cast<ITimeEditorRow>().Concat(comments)
            .OrderBy(row =>
            {
                var index = Array.FindIndex(entries, entry => row.IsActive[entry]);
                return index >= 0 ? index : int.MaxValue;
            })
            .ThenBy(row => row.SortOrder)
            .ToArray();
        var result = new List<ITimeEditorRow>();
        var emitted = new HashSet<ITimeEditorRow>();

        void AddRow(ITimeEditorRow row)
        {
            if (!emitted.Add(row)) return;
            result.Add(row);

            if (row.GroupsRelatedRows)
            {
                var selectedEntries = entries.Where(entry => row.IsActive[entry]).ToArray();
                var related = orderedRows.OfType<CommentViewModel>()
                    .Where(comment => selectedEntries.Any(entry => comment.IsActive[entry]))
                    .OrderBy(comment => comment.SortOrder);
                foreach (var comment in related)
                {
                    AddRow(comment);
                }
            }
        }

        foreach (var row in orderedRows)
        {
            AddRow(row);
        }
        return result.ToArray();
    }

    /// <summary>
    /// The project and activity currently chosen in the activity row of the first time entry the work item is selected on.
    /// </summary>
    private ActivityViewModel? GetActivity(CommentViewModel comment)
    {
        var entry = TimeEntries.FirstOrDefault(entry => comment.IsActive[entry]);
        if (entry == null)
        {
            return null;  //Not selected on any entry, so there is no activity to validate against
        }

        return ActivityAssignments.Rows.SingleOrDefault(row => row.IsActive[entry]);
    }

    private void OnActivitySelectionChanged(ActivityViewModel viewModel, (int? ProjectId, int? ActivityId) selection)
    {
        viewModel.ProjectId = selection.ProjectId;
        viewModel.ActivityId = selection.ActivityId;
    }

    protected override void OnParametersSet()
    {
        TimeEntries = TimeEntries
            .Where(t => !t.Exported)
            .OrderBy(t => t.Begin)
            .ToArray();

        if (TimeEntries.Length == 0)
        {
            return;
        }

        Day = TimeEntries.Select(t => t.ParentActivitySummary.ParentProjectSummary.ParentDay).Distinct().Single();

        ActivityAssignments = new ActivityAssignments(TimeEntries);
        Comments = BuildComments();
        _initialRows = OrderRows(TimeEntries, ActivityAssignments.Rows, Comments);
        Validate();

        base.OnParametersSet();
    }

    private void Validate()
    {
        TimeOverlappingValidationMessage = TimeEntries.Any(t => t.IsOverlapping) ? "Time entries are overlapping" : string.Empty;
        ActivityValidationMessage = GetActivityValidationMessage();

        foreach (var entry in TimeEntries)
        {
            var activeComments = Comments
                .Where(c => c.IsActive[entry])
                .Where(c => !string.IsNullOrEmpty(c.KimaiDescription))
                .ToArray();
            if (activeComments.None())
            {
                AttentionRequired = AttentionRequiredCssClass.Yes;
                CommentRequiredValidationMessage = "Enter at least one comment per time entry";
                return;
            }
            if (activeComments.OfType<WorkItemCommentViewModel>().Any(c => c.AttentionRequired))
            {
                AttentionRequired = AttentionRequiredCssClass.Yes;
                return;
            }
            CommentRequiredValidationMessage = string.Empty;
        }
        
        AttentionRequired = string.IsNullOrEmpty(TimeOverlappingValidationMessage) 
                            && string.IsNullOrEmpty(ActivityValidationMessage)
            ? AttentionRequiredCssClass.No 
            : AttentionRequiredCssClass.Yes;
    }

    private string GetActivityValidationMessage()
    {
        var activityMsg = new StringBuilder();

        var activities = TimeEntries.Select(entry => entry.ParentActivitySummary).Distinct().ToArray();
        if (activities.Any(activity => !activity.IsActive)) activityMsg.AppendLine("Activity is not active.");
        if (activities.Any(activity => !activity.ParentProjectSummary.IsActive)) activityMsg.AppendLine("Project is not active.");
        if (activities.Any(activity => !activity.ParentProjectSummary.CustomerIsActive)) activityMsg.AppendLine("Customer is not active.");
        if (activities.Any(activity => activity.ActivityName == "TBD")) activityMsg.AppendLine("Activity is To Be Determined.");
        if (activities.Any(activity => activity.ParentProjectSummary.ProjectName == "TBD")) activityMsg.AppendLine("Project is To Be Determined.");

        return activityMsg.ToString();
    }

    private AttentionRequiredCssClass AttentionRequired { get; set; } = AttentionRequiredCssClass.No;
    private string CommentRequiredValidationMessage { get; set; } = string.Empty;
    private string TimeOverlappingValidationMessage { get; set; } = string.Empty;
    private string ActivityValidationMessage { get; set; } = string.Empty;

    private List<CommentViewModel> BuildComments()
    {
        var comments = BuildWorkItemComments()
            .Concat(BuildPullRequestComments())
            .Concat(BuildTextComments())
            .ToList();

        foreach (var comment in comments)
        {
            comment.HasChanged += OnCommentHasChanged;
        }

        return comments;
    }

    private List<WorkItemCommentViewModel> BuildWorkItemComments()
    {
        return TimeEntries
            .SelectWhereHasValue(entry => entry.Task)
            .Distinct()
            .Select(workItem => WorkItemCommentViewModel
                .FromExisting(
                    workItem ?? throw new InvalidOperationException()
                    , TimeEntries
                    , _unexportedTime
                ).With(x => x.WorkItemActivatedAsync += OnWorkItemActivatedAsync))
            .ToList();
    }

    private IEnumerable<CommentViewModel> BuildPullRequestComments()
    {
        return TimeEntries
            .SelectMany(entry => entry.PullRequests)
            .DistinctBy(pr => pr.Id)
            .Select(pr => PullRequestCommentViewModel.FromExisting(pr, TimeEntries)
                .With(vm => vm.PullRequestActivatedAsync += OnPullRequestActivatedAsync));
    }

    private List<CommentViewModel> BuildTextComments()
    {
        var timeEntryComments = TimeEntries.ToDictionary(t => t, _ => new List<(CommentType, string)>());

        foreach (var entry in TimeEntries)
        {
            timeEntryComments[entry].AddRange(SplitComment(CommentType.Other, entry));
            timeEntryComments[entry].AddRange(SplitComment(CommentType.Accomplishment, entry));
            timeEntryComments[entry].AddRange(SplitComment(CommentType.Impediment, entry));
            timeEntryComments[entry].AddRange(SplitComment(CommentType.Learning, entry));
        }

        return timeEntryComments
            .SelectMany(kvp => kvp.Value.Select(x =>
            {
                var (type, comment) = x;
                return new { TimeEntry = kvp.Key, Type = type, Text = comment };
            }))
            .GroupBy(
                map => new { map.Type, map.Text }
                , map => map.TimeEntry
                , (key, g) => CommentViewModel.FromExisting(key.Type, key.Text, TimeEntries, g))
            .ToList();
    }

    private static IEnumerable<(CommentType, string)> SplitComment(CommentType type, TimeEntry timeEntry)
    {
        var value = type.GetComment(timeEntry);

        if (value == null)
        {
            return [];
        }

        return value.Split('\n')
            .SelectWhereHasValue(x => string.IsNullOrWhiteSpace(x) ? null : x.Trim())
            .Select(x => (type, x));
    }

    #region Save/Close Dialog

    [Parameter] public EventCallback OnOpening { get; set; }
    [Parameter] public EventCallback OnSaved { get; set; }
    [Parameter] public EventCallback OnClosed { get; set; }

    public VisibleCssClass DialogVisible { get; set; } = VisibleCssClass.Hidden;

    private async Task ShowDialogAsync()
    {
        await OnOpening.InvokeAsync();
        DialogVisible = VisibleCssClass.Visible;
        LinkedWorkItems = [];
        LinkedPullRequests = [];
        if (ConnectionSettingsStore.GetAzureDevOpsSettings().Enabled)
        {
            await LoadUnexportedTimeAsync();
            await LoadLinkedWorkItemsAsync();
            await LoadLinkedPullRequestsAsync();
        }
    }

    private async Task LoadUnexportedTimeAsync()
    {
        _unexportedTime = await StandUpService.GetUnexportedWorkItemTimeEntriesAsync();
        foreach (var comment in Comments.OfType<WorkItemCommentViewModel>())
        {
            comment.SetUnexportedTime(_unexportedTime);
        }
        Validate();
    }

    private async Task CloseClickAsync()
    {
        //On cancel - reset the ViewModel
        ActivityAssignments = new ActivityAssignments(TimeEntries);
        Comments = BuildComments();
        _initialRows = OrderRows(TimeEntries, ActivityAssignments.Rows, Comments);
        Validate();

        //Close the dialog
        DialogVisible = VisibleCssClass.Hidden;
        await OnClosed.InvokeAsync();
    }

    private async Task SaveClickAsync()
    {
        try
        {
            ActivityAssignments.Validate();

            await SaveAzureDevOpsTaskAsync();
            await SaveKimaiTimeEntriesAsync();
        }
        catch (Exception ex)
        {
            AlertService.BroadcastAlert(ex);
            return;
        }

        DialogVisible = VisibleCssClass.Hidden;
        await OnSaved.InvokeAsync();
        await OnClosed.InvokeAsync();
    }

    private async Task SaveAzureDevOpsTaskAsync()
    {
        foreach (var comment in Comments.OfType<WorkItemCommentViewModel>().Where(x => x.WorkItem != null))
        {
            var workItem = comment.WorkItem ?? throw new InvalidOperationException();
            if (workItem.AssignedTo != Person.Me)
            {
                return;  //Nothing to save.  Can't save other person's work item.
            }

            var remainingTime = comment.UnexportedTime + comment.SelectedTime + TimeSpan.FromHours(comment.TimeRemainingInput);

            await WorkItemUpdateService.UpdateTaskAsync(workItem, comment.State, remainingTime);
        }
    }

    private async Task SaveKimaiTimeEntriesAsync()
    {
        var updates = ActivityAssignments.BuildUpdates();
        AddDescriptionUpdates(updates);

        await StandUpService.UpdateTimeEntriesAsync(Day, updates);
    }

    private void AddDescriptionUpdates(Dictionary<int, KimaiFieldUpdater[]> updates)
    {
        foreach (var entry in TimeEntries)
        {
            updates[entry.Id] = updates[entry.Id]
                .Prepend(new DescriptionUpdater(GetTimeEntryDescription(entry)))
                .ToArray();
        }
    }

    private string GetTimeEntryDescription(TimeEntry entry)
    {
        var comments = Comments
            .Where(comment => comment.IsActive[entry])
            .OrderBy(comment => comment.Type)
            .SelectWhereHasValue(comment => comment.KimaiDescription?.Trim())
            .Distinct();
        return string.Join("\r\n", comments);
    }

    #endregion Save/Close Dialog

    #region Add Comment

    protected PullRequest[] LinkedPullRequests { get; set; } = [];
    protected WorkItem[] LinkedWorkItems { get; set; } = [];

    protected async Task LoadLinkedWorkItemsAsync()
    {
        LinkedWorkItems = [];
        var pullRequests = Comments.OfType<PullRequestCommentViewModel>()
            .SelectWhereHasValue(vm => vm.PullRequest)
            .DistinctBy(pr => pr.Id)
            .ToArray();
        if (pullRequests.Length == 0)
        {
            return;
        }

        var currentUser = await UserService.GetCurrentUserAsync();
        var workItems = new List<WorkItem>();
        foreach (var pr in pullRequests)
        {
            try
            {
                await PullRequestService.AddWorkItemsToPullRequestsAsync([pr]);
                workItems.AddRange(pr.WorkItems);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to load work items linked to pull request {PullRequestId}", pr.Id);
                AlertService.BroadcastAlert(ex);
            }
        }

        var loadedWorkItems = new List<WorkItem>();
        foreach (var linkedWorkItem in workItems.DistinctBy(wi => wi.Id))
        {
            try
            {
                var workItem = linkedWorkItem;
                if (workItem.Type == WorkItemType.Task && workItem.Parent?.Type == WorkItemType.Unknown)
                {
                    workItem = await StandUpService.GetWorkItemAsync(workItem.Id)
                        ?? throw new InvalidOperationException($"Linked work item D#{workItem.Id} could not be loaded.");
                }
                loadedWorkItems.Add(workItem);
                if (workItem.Type.CanAssignToBoard)
                {
                    await StandUpService.GetChildWorkItemsAsync(workItem);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to load related tasks for work item {WorkItemId}", linkedWorkItem.Id);
                AlertService.BroadcastAlert(ex);
            }
        }

        if (pullRequests.SequenceEqual(Comments.OfType<PullRequestCommentViewModel>()
                .SelectWhereHasValue(vm => vm.PullRequest).DistinctBy(pr => pr.Id)))
        {
            LinkedWorkItems = GetLinkedWorkItemChoices(loadedWorkItems, currentUser);
        }
    }

    /// <summary>
    /// Gets work items for the Add Work Item split button.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This starts with the work items that are linked to PRs.
    /// However, it searches through the Parent and Children to get the board items (PBIs or Bugs)
    /// and any tasks that are children that are assigned to the current user and in the same sprint.
    /// </para>
    /// </remarks>
    /// <param name="linkedWorkItems"></param>
    /// <param name="currentUser"></param>
    /// <returns></returns>
    protected static WorkItem[] GetLinkedWorkItemChoices(IEnumerable<WorkItem> linkedWorkItems, Person currentUser)
    {
        var workItems = linkedWorkItems.ToArray();
        var boardItems = workItems.Where(wi => wi.Type.CanAssignToBoard && wi.State != ScrumState.Removed).ToArray();
        var tasks = workItems.Where(wi => wi.Type == WorkItemType.Task)
            .Concat(boardItems.SelectMany(wi => wi.Children))
            .Where(wi => wi.Type == WorkItemType.Task && wi.State != ScrumState.Removed)
            .Where(wi => currentUser != Person.Empty && wi.AssignedTo == currentUser && wi.Parent != null
                && !string.IsNullOrEmpty(wi.IterationPath) && wi.IterationPath == wi.Parent.IterationPath);
        return boardItems.Concat(tasks).DistinctBy(wi => wi.Id)
            .OrderBy(wi => (wi.Parent?.Type.CanAssignToBoard ?? false ? (double?)wi.Parent.AbsolutePriority : null) ?? wi.AbsolutePriority)
            .ThenBy(wi => wi.Type).ThenBy(wi => wi.Id)
            .ToArray();
    }

    private async Task AddLinkedWorkItemAsync(WorkItem workItem)
    {
        var comment = Comments.OfType<WorkItemCommentViewModel>().FirstOrDefault(vm => vm.WorkItem?.Id == workItem.Id);
        if (comment == null)
        {
            comment = WorkItemCommentViewModel.FromNew(TimeEntries, _unexportedTime);
            comment.WorkItemActivatedAsync += OnWorkItemActivatedAsync;
            comment.HasChanged += OnCommentHasChanged;
            Comments.Add(comment);
        }
        comment.SetWorkItem(workItem);
        if (workItem.Type.CanAssignToBoard)
        {
            await StandUpService.GetChildWorkItemsAsync(workItem);
            comment.IsAddChildExpanded = ExpandableCssClass.Expanded;
        }
        var entry = TimeEntries.Last();
        if (!comment.IsActive[entry])
        {
            await comment.ToggleActiveAsync(entry);
        }
        await LoadLinkedPullRequestsAsync();
        Validate();
    }

    protected async Task LoadLinkedPullRequestsAsync()
    {
        LinkedPullRequests = [];
        var workItems = Comments.OfType<WorkItemCommentViewModel>()
            .SelectWhereHasValue(vm => vm.WorkItem)
            .ToArray();
        var parents = new List<WorkItem>();
        foreach (var parent in workItems.SelectWhereHasValue(wi => wi.Parent).DistinctBy(wi => wi.Id))
        {
            if (parent.Type != WorkItemType.Unknown)
            {
                parents.Add(parent);
                continue;
            }

            var loadedParent = await StandUpService.GetWorkItemAsync(parent.Id);
            if (loadedParent != null)
            {
                parents.Add(loadedParent);
            }
            else
            {
                AlertService.BroadcastAlert($"Parent work item D#{parent.Id} could not be loaded for linked pull requests.");
            }
        }

        var ids = workItems.Concat(parents)
            .SelectMany(wi => wi.PullRequests)
            .Select(pr => pr.Id)
            .Distinct()
            .OrderBy(id => id);
        var pullRequests = new List<PullRequest>();
        foreach (var id in ids)
        {
            try
            {
                var pr = await PullRequestService.GetPullRequestAsync(id);
                if (pr.Status != Status.Abandoned)
                {
                    pullRequests.Add(pr);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to load linked pull request {PullRequestId}", id);
                AlertService.BroadcastAlert(ex);
            }
        }
        if (workItems.SequenceEqual(Comments.OfType<WorkItemCommentViewModel>().SelectWhereHasValue(vm => vm.WorkItem)))
        {
            LinkedPullRequests = pullRequests.ToArray();
        }
    }

    private async Task AddLinkedPullRequestAsync(PullRequest pullRequest)
    {
        var comment = Comments.OfType<PullRequestCommentViewModel>()
            .FirstOrDefault(vm => vm.PullRequest?.Id == pullRequest.Id);
        if (comment == null)
        {
            comment = PullRequestCommentViewModel.FromNew(TimeEntries);
            comment.PullRequestActivatedAsync += OnPullRequestActivatedAsync;
            comment.HasChanged += OnCommentHasChanged;
            comment.SetPullRequest(pullRequest);
            Comments.Add(comment);
        }
        else
        {
            comment.SetPullRequest(pullRequest);
        }

        var entry = TimeEntries.Last();
        if (!comment.IsActive[entry])
        {
            await comment.ToggleActiveAsync(entry);
        }
        else
        {
            await LoadLinkedWorkItemsAsync();
        }
        Validate();
    }

    private void AddComment(CommentType type)
    {
        var comment = type == CommentType.WorkItem ? WorkItemCommentViewModel.FromNew(TimeEntries, _unexportedTime).With(x => x.WorkItemActivatedAsync += OnWorkItemActivatedAsync)
            : type == CommentType.PullRequest ? PullRequestCommentViewModel.FromNew(TimeEntries).With(x => x.PullRequestActivatedAsync += OnPullRequestActivatedAsync)
            : CommentViewModel.FromNew(type, TimeEntries);

        comment.HasChanged += OnCommentHasChanged;

        Comments.Add(comment);
        FocusRequest = comment;
        Validate();
    }

    private void OnCommentHasChanged(object? sender, EventArgs e)
    {
        Validate();
    }


    private async Task OnWorkItemActivatedAsync(object? sender, EventArgs e)
    {
        var workItem = sender as WorkItemCommentViewModel 
                       ?? throw new ArgumentException($"value should be a {nameof(WorkItemCommentViewModel)}", nameof(sender));
     
        var otherWorkItems = Comments
            .OfType<WorkItemCommentViewModel>()
            .Where(vm => vm != workItem);

        foreach (var other in otherWorkItems)
        {
            foreach (var entry in TimeEntries)
            {
                if (workItem.IsActive[entry] && other.IsActive[entry])
                {
                    await other.ToggleActiveAsync(entry);
                }
            }
        }
        StateHasChanged();
    }

    private async Task OnPullRequestActivatedAsync(object? sender, EventArgs e)
    {
        var pullRequest = sender as PullRequestCommentViewModel
                          ?? throw new ArgumentException($"value should be a {nameof(PullRequestCommentViewModel)}", nameof(sender));

        var otherPullRequests = Comments
            .OfType<PullRequestCommentViewModel>()
            .Where(vm => vm != pullRequest && vm.PullRequest?.Id == pullRequest.PullRequest?.Id)
            .ToArray();

        foreach (var other in otherPullRequests)
        {
            Comments.Remove(other);
            other.HasChanged -= OnCommentHasChanged;
            other.PullRequestActivatedAsync -= OnPullRequestActivatedAsync;

            foreach (var entry in TimeEntries)
            {
                if (other.IsActive[entry] && !pullRequest.IsActive[entry])
                {
                    await pullRequest.ToggleActiveAsync(entry);
                }
            }
        }
        Validate();
        await LoadLinkedWorkItemsAsync();
        StateHasChanged();
    }

    private CommentViewModel? FocusRequest { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (FocusRequest != null)
        {
            await FocusRequest.TextBox.FocusAsync();
            FocusRequest = null;
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    #endregion

    private IEnumerable<CommentType> AllCommentTypes()
    {
        if (ConnectionSettingsStore.GetAzureDevOpsSettings().Enabled)
        {
            return CommentType.All();
        }

        var disabledTypes = new List<CommentType>();
        disabledTypes.Add(CommentType.WorkItem);
        disabledTypes.Add(CommentType.PullRequest);

        return CommentType.All().Except(disabledTypes);
    }
}

internal class AttentionRequiredCssClass : CssClass
{
    private AttentionRequiredCssClass(string className) : base(className)
    {
    }

    public static readonly AttentionRequiredCssClass Yes = new("attention-required");
    public static readonly AttentionRequiredCssClass No = new(string.Empty);
}