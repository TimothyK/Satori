using CodeMonkeyProjectiles.Linq;
using Microsoft.VisualStudio.Threading;
using Satori.AppServices.Extensions;
using Satori.AppServices.Services.CommentParsing;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;
using WorkItem = Satori.AppServices.ViewModels.WorkItems.WorkItem;

namespace Satori.Pages.Components.TimeEditor.ViewModels;

public class WorkItemCommentViewModel : CommentViewModel
{
    private UnexportedTimeEntry[] _allUnexportedTime;

    #region Constructors

    private WorkItemCommentViewModel(WorkItem? workItem, TimeEntry[] allTimeEntries, IEnumerable<TimeEntry> activeTimeEntries, UnexportedTimeEntry[] unexportedTime)
        : base(
            CommentType.WorkItem
            , CommentType.WorkItem.GetComment(allTimeEntries.FirstOrDefault(entry => entry.Task == workItem))
            , allTimeEntries
            , activeTimeEntries)
    {
        _allUnexportedTime = unexportedTime;


        if (workItem != null)
        {
            SetWorkItem(workItem);
        }
    }

    public static WorkItemCommentViewModel FromNew(TimeEntry[] timeEntries, UnexportedTimeEntry[] unexportedTime)
    {
        var vm = new WorkItemCommentViewModel(workItem: null, timeEntries, [], unexportedTime);
        return vm;
    }
    public static WorkItemCommentViewModel FromExisting(WorkItem workItem, TimeEntry[] timeEntries, UnexportedTimeEntry[] unexportedTime)
    {
        var vm = new WorkItemCommentViewModel(workItem, timeEntries, timeEntries.Where(entry => entry.Task == workItem), unexportedTime);
        return vm;
    }

    #endregion

    #region WorkItem

    public WorkItem? WorkItem { get; private set; }

    public void SetWorkItem(WorkItem workItem)
    {
        WorkItem = workItem;
        Text = KimaiDescription;

        State = workItem.State;

        ResetUnexportedTime();
        TimeRemainingInput = TimeRemaining?.TotalHours.ToNearest(0.1) ?? 0.0;
        OnHasChanged();
    }

    /// <summary>
    /// Replaces the set of all the user's time entries that are not exported yet.
    /// Only the entries for this work item, that are not in this dialog, are used to compute <see cref="UnexportedTime"/>.
    /// </summary>
    public void SetUnexportedTime(UnexportedTimeEntry[] unexportedTime)
    {
        _allUnexportedTime = unexportedTime;
        if (WorkItem == null)
        {
            return;
        }

        ResetUnexportedTime();
        TimeRemainingInput = TimeRemaining?.TotalHours.ToNearest(0.1) ?? 0.0;
        OnHasChanged();
    }

    private void ResetUnexportedTime()
    {
        var dialogEntryIds = TimeEntries.Select(entry => entry.Id).ToHashSet();
        UnexportedTimeEntries = _allUnexportedTime
            .Where(entry => entry.WorkItemId == WorkItem?.Id)
            .Where(entry => !dialogEntryIds.Contains(entry.Id))
            .ToArray();

        SetTimeRemaining();
    }

    public override string? KimaiDescription => WorkItem?.ToKimaiDescription();

    public IEnumerable<WorkItem> Children
    {
        get
        {
            if (WorkItem == null || WorkItem.Type == WorkItemType.Task)
            {
                return [];
            }

            return WorkItem.Children
                .Where(t => t.Type != WorkItemType.Task || (t.AssignedTo == Person.Me && t.IterationPath == WorkItem.IterationPath))
                .Where(t => t.Type == WorkItemType.Task || t.State < ScrumState.Done);
        }
    }

    public ExpandableCssClass IsAddChildExpanded { get; set; } = ExpandableCssClass.Collapsed;

    #endregion WorkItem

    #region State

    public ScrumState State { get; set; } = ScrumState.Unknown;

    public void SetState(ScrumState state)
    {
        State = state;
        SetTimeRemaining();
        OnHasChanged();
    }

    #endregion State

    #region TimeRemaining

    private double _timeRemainingInput;

    public double TimeRemainingInput
    {
        get => _timeRemainingInput;
        set
        {
            _timeRemainingInput = value;
            OnHasChanged();
        }
    }

    private UnexportedTimeEntry[] UnexportedTimeEntries { get; set; } = [];

    /// <summary>
    /// Time against <see cref="WorkItem"/> that is not exported yet and not under edit.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is a *constant* amount that should be removed from RemainingWork read from AzDO.
    /// </para>
    /// <para>
    /// By issue #88 it might not be constant.  One of the time entries might be actively timed.
    /// It needs to be recomputed with based on the current clock time.
    /// </para>
    /// <para>
    /// For typical use cases the active time entry would likely be in <see cref="SelectedTime"/>, not in <see cref="UnexportedTimeEntries"/>.
    /// However, it is possible.  You'd have to be editing yesterday's unexported time, while actively timing the same AzDO task today.
    /// </para>
    /// </remarks>
    public TimeSpan UnexportedTime => UnexportedTimeEntries.Select(entry => entry.TotalTime).Sum();

    public TimeSpan? TimeRemaining { get; set; }

    private void SetTimeRemaining()
    {
        if (State.IsNotIn(ScrumState.ToDo, ScrumState.InProgress))
        {
            TimeRemaining = null;
            return;
        }

        var updateInput = Math.Abs((TimeRemaining?.TotalHours ?? 0.0) - TimeRemainingInput) < 0.1;
        TimeRemaining = WorkItem?.RemainingWork - UnexportedTime - SelectedTime;
        if (updateInput)
        {
            TimeRemainingInput = TimeRemaining?.TotalHours.ToNearest(0.1) ?? 0.0;
        }
    }

    /// <summary>
    /// Time in the dialog that is selected for this work item.
    /// </summary>
    public TimeSpan SelectedTime => SumTotalTime(TimeEntries.Where(entry => IsActive[entry]).ToArray());

    private static TimeSpan SumTotalTime(TimeEntry[] timeEntries)
    {
        var activeTimeEntry = timeEntries.SingleOrDefault(entry => entry.IsRunning);
        if (activeTimeEntry != null)
        {
            activeTimeEntry.TotalTime = DateTimeOffset.UtcNow - activeTimeEntry.Begin;
        }

        return timeEntries
            .Select(entry => entry.TotalTime)
            .Sum();
    }

    #endregion TimeRemaining

    #region Create New Task

    public string? NewTaskTitleInput { get; set; }
    public string? NewTaskTitleInputValidationErrorMessage { get; set; }
    
    #endregion Create New Task

    #region Activation

    public event AsyncEventHandler<CancelEventArgs>? WorkItemActivatingAsync;
    public event AsyncEventHandler? WorkItemActivatedAsync;

    protected virtual async Task<CancelEventArgs> OnWorkItemActivatingAsync()
    {
        var e = new CancelEventArgs();
        if (WorkItemActivatingAsync != null)
        {
            await WorkItemActivatingAsync.InvokeAsync(this, e);
        }
        return e;
    }

    protected virtual async Task OnWorkItemActivatedAsync()
    {
        if (WorkItemActivatedAsync != null)
        {
            await WorkItemActivatedAsync.InvokeAsync(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The ToggleActive button also serves as the Add button to add a new work item.
    /// The Add functionality is handled by <see cref="OnWorkItemActivatingAsync"/>.
    /// </summary>
    /// <param name="timeEntry"></param>
    public override async Task ToggleActiveAsync(TimeEntry timeEntry)
    {
        if (!IsActive[timeEntry])
        {
            var e = await OnWorkItemActivatingAsync();
            if (e.Cancel)
            {
                return;
            }
        }

        await base.ToggleActiveAsync(timeEntry);
        SetTimeRemaining();

        if (IsActive[timeEntry])
        {
            await OnWorkItemActivatedAsync();
        }
    }

    #endregion

    #region Validation

    protected override void OnHasChanged()
    {
        var stateValidationMessage = string.Empty;
        var timeRemainingInputValidationMessage = string.Empty;
        var isTaskMine = true;

        try
        {
            if (WorkItem == null || WorkItem.Type != WorkItemType.Task)
            {
                return;
            }

            stateValidationMessage = State == ScrumState.ToDo 
                ? "It is not recommended that time is entered against tasks that are still 'To Do'.  Change the state to In Progress" 
                : string.Empty;
            var isTimingDoneTask = State == ScrumState.Done
                                   && TimeEntries
                                       .Where(timeEntry => IsActive[timeEntry])
                                       .Any(timeEntry => timeEntry.IsRunning);
            if (isTimingDoneTask)
            {
                stateValidationMessage = "Actively timing a done task.  Please move the task back to 'In Progress'";
            }

            if (State.IsIn(ScrumState.ToDo, ScrumState.InProgress) && TimeRemainingInput <= 0.0)
            {
                timeRemainingInputValidationMessage = "Enter a current estimate for the time remaining, or mark the task as Done";
            }
            else
            {
                timeRemainingInputValidationMessage = string.Empty;
            }

            isTaskMine = WorkItem.AssignedTo == Person.Me;

            base.OnHasChanged();
        }
        finally
        {
            StateValidationMessage = stateValidationMessage;
            TimeRemainingInputValidationMessage = timeRemainingInputValidationMessage;
            IsTaskMine = isTaskMine;
            base.OnHasChanged();
        }
    }

    public bool AttentionRequired => 
        !string.IsNullOrEmpty(StateValidationMessage)
        || !string.IsNullOrEmpty(TimeRemainingInputValidationMessage)
        || !IsTaskMine;

    public string StateValidationMessage { get; set; } = string.Empty;
    public string TimeRemainingInputValidationMessage { get; set; } = string.Empty;
    public bool IsTaskMine { get; set; }

    #endregion Validation

}