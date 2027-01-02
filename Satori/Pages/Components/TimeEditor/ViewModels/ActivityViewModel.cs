using Satori.AppServices.ViewModels.Abstractions;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;

namespace Satori.Pages.Components.TimeEditor.ViewModels;

public sealed class ActivityViewModel(ActivitySummary? activity, TimeEntry[] entries, IEnumerable<TimeEntry> activeEntries) : ITimeEditorRow, IActivity
{
    internal const int EditorRowSortOrder = 0;
    int ITimeEditorRow.SortOrder => EditorRowSortOrder;
    bool ITimeEditorRow.GroupsRelatedRows => true;

    public ActivitySummary? InitialActivity { get; } = activity;
    public int? ProjectId { get; set; } = activity?.ParentProjectSummary.ProjectId;
    public int? ActivityId { get; set; } = activity?.ActivityId;
    public Dictionary<TimeEntry, SelectionActiveCssClass> IsActive { get; } = entries
        .ToDictionary(entry => entry, entry => (SelectionActiveCssClass)activeEntries.Contains(entry));
}