using Microsoft.AspNetCore.Components;
using Satori.AppServices.ViewModels.DailyStandUps;

namespace Satori.Pages.Components.TimeEditor;

public partial class EditActivity
{
    [Parameter]
    public required ActivitySummary Activity { get; set; }
}
