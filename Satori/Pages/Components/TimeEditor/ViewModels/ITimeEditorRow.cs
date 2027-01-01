using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Pages.Components.TimeEditor.ViewModels.Models;

namespace Satori.Pages.Components.TimeEditor.ViewModels;

public interface ITimeEditorRow
{
    Dictionary<TimeEntry, SelectionActiveCssClass> IsActive { get; }
    int SortOrder { get; }
    bool GroupsRelatedRows { get; }
}