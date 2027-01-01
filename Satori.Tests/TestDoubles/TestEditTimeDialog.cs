using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Satori.AppServices.Models;
using Satori.AppServices.Services;
using Satori.AppServices.Services.Abstractions;
using Satori.AppServices.ViewModels;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.AppServices.ViewModels.PullRequests;
using Satori.AppServices.ViewModels.WorkItems;
using Satori.AzureDevOps;
using Satori.Kimai;
using Satori.Pages.Components.TimeEditor;
using System.Diagnostics.CodeAnalysis;
using Satori.Pages.Components.TimeEditor.ViewModels;

namespace Satori.Tests.TestDoubles;

internal sealed class TestEditTimeDialog : EditTimeDialog
{
    [SetsRequiredMembers]
    public TestEditTimeDialog() => TimeEntries = [];

    /// <summary>
    /// Creates the dialog through a Blazor <see cref="Renderer"/>, so the [Inject] properties are populated from DI.
    /// </summary>
    public static TestEditTimeDialog Create(Mock<IAzureDevOpsServer> azureDevOpsServer, Mock<IAlertService> alertServer,
        TimeEntry[] entries)
    {
        var services = new ServiceCollection()
            .AddSingleton(azureDevOpsServer.Object)
            .AddSingleton(Mock.Of<IKimaiServer>())
            .AddSingleton(alertServer.Object)
            .AddSingleton(Mock.Of<IConnectionSettingsStore>())
            .AddSingleton(Mock.Of<IDailyActivityExporter>())
            .AddSingleton(Mock.Of<ITaskAdjustmentExporter>())
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton<UserService>()
            .AddSingleton<PullRequestService>()
            .AddSingleton<StandUpService>()
            .AddSingleton<WorkItemUpdateService>()
            .BuildServiceProvider();

        using var renderer = new InstantiatingRenderer(services);
        var dialog = (TestEditTimeDialog)renderer.Instantiate(typeof(TestEditTimeDialog));
        dialog.TimeEntries = entries;
        return dialog;
    }

    public new List<CommentViewModel> Comments
    {
        get => base.Comments;
        set => base.Comments = value;
    }

    public new PullRequest[] LinkedPullRequests
    {
        get => base.LinkedPullRequests;
        set => base.LinkedPullRequests = value;
    }

    public new WorkItem[] LinkedWorkItems
    {
        get => base.LinkedWorkItems;
        set => base.LinkedWorkItems = value;
    }

    public void Initialize() => base.OnParametersSet();

    public new static ITimeEditorRow[] OrderRows(TimeEntry[] entries, IEnumerable<ActivityViewModel> activities,
        IEnumerable<CommentViewModel> comments) => EditTimeDialog.OrderRows(entries, activities, comments);

    public new Task LoadLinkedPullRequestsAsync() => base.LoadLinkedPullRequestsAsync();

    public new Task LoadLinkedWorkItemsAsync() => base.LoadLinkedWorkItemsAsync();

    public new static WorkItem[] GetLinkedWorkItemChoices(IEnumerable<WorkItem> linkedWorkItems, Person currentUser) =>
        EditTimeDialog.GetLinkedWorkItemChoices(linkedWorkItems, currentUser);

    // RenderBatch is required to subclass Renderer, which is the supported way to get DI-injected component instances
#pragma warning disable BL0006
    private sealed class InstantiatingRenderer(IServiceProvider services)
        : Renderer(services, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public IComponent Instantiate(Type componentType) => InstantiateComponent(componentType);

        protected override void HandleException(Exception exception) => throw exception;

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
    }
#pragma warning restore BL0006
}
