namespace Satori.AppServices.ViewModels.DailyStandUps;

/// <summary>
/// A Kimai time entry that is not exported yet, and the Azure DevOps work item it is recorded against.
/// </summary>
public record UnexportedTimeEntry(int Id, int WorkItemId, DateTimeOffset Begin, DateTimeOffset? End)
{
    public bool IsRunning => End == null;

    public TimeSpan TotalTime => (End ?? DateTimeOffset.UtcNow) - Begin;
}
