using System.Diagnostics.CodeAnalysis;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Pages.StandUp.Components;

namespace Satori.Tests.TestDoubles;

internal sealed class TestEditStandUpDialog : EditStandUpDialog
{
    [SetsRequiredMembers]
    public TestEditStandUpDialog(TimeEntry[] entries) => TimeEntries = entries;
}
