namespace Satori.AppServices.ViewModels.Abstractions;

/// <summary>
/// Identifies a Kimai project and activity.  Either value may be null when the selection is incomplete.
/// </summary>
public interface IActivity
{
    int? ProjectId { get; }
    int? ActivityId { get; }
}
