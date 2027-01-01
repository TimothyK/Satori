using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;
using ActivityUpdater = Satori.Kimai.Models.ActivityUpdater;
using KimaiFieldUpdater = Satori.Kimai.Models.KimaiFieldUpdater;
using ProjectUpdater = Satori.Kimai.Models.ProjectUpdater;

namespace Satori.Pages.Components.TimeEditor.ViewModels;

public sealed class ActivityAssignments(TimeEntry[] entries)
{
    public List<ActivityRow> Rows { get; } = entries.GroupBy(entry => entry.ParentActivitySummary)
        .Select(group => new ActivityRow(group.Key, entries, group)).ToList();

    public void Add() => Rows.Add(new ActivityRow(null, entries, []));

    public void Toggle(ActivityRow row, TimeEntry entry)
    {
        var activate = !row.IsActive[entry];
        foreach (var other in Rows)
        {
            if (activate || other == row)
            {
                other.IsActive[entry] = other == row && activate;
            }
        }
    }

    public void Validate()
    {
        foreach (var row in Rows.Where(row => row.IsActive.Values.Any(value => value)))
        {
            if (row.ProjectId == null || row.ActivityId == null)
            {
                throw new InvalidOperationException("Select a project and activity for every assigned activity row before saving.");
            }
        }
    }

    public Dictionary<int, KimaiFieldUpdater[]> BuildUpdates()
    {
        Validate();
        return entries.ToDictionary(entry => entry.Id, entry =>
        {
            var row = Rows.SingleOrDefault(row => row.IsActive[entry]);
            var fields = new List<KimaiFieldUpdater>();
            if (row != null)
            {
                fields.Add(new ProjectUpdater(row.ProjectId!.Value));
                fields.Add(new ActivityUpdater(row.ActivityId!.Value));
            }
            return fields.ToArray();
        });
    }
}

public sealed class ActivityRow(ActivitySummary? activity, TimeEntry[] entries, IEnumerable<TimeEntry> activeEntries)
{
    public ActivitySummary? InitialActivity { get; } = activity;
    public int? ProjectId { get; set; } = activity?.ParentProjectSummary.ProjectId;
    public int? ActivityId { get; set; } = activity?.ActivityId;
    public Dictionary<TimeEntry, SelectionActiveCssClass> IsActive { get; } = entries
        .ToDictionary(entry => entry, entry => (SelectionActiveCssClass)activeEntries.Contains(entry));
}
