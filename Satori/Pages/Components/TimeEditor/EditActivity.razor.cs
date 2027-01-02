using Microsoft.AspNetCore.Components;
using Satori.AppServices.ViewModels.Abstractions;
using Satori.AppServices.ViewModels.DailyStandUps;
using Satori.Kimai;
using Satori.Kimai.ViewModels;

namespace Satori.Pages.Components.TimeEditor;

public partial class EditActivity
{
    [Parameter]
    public ActivitySummary? Activity { get; set; }

    [Parameter]
    public EventCallback<(int? ProjectId, int? ActivityId)> SelectionChanged { get; set; }

    [Inject]
    private IKimaiServer KimaiServer { get; set; } = null!;

    private Customers? _customers;
    private Customer? _selectedCustomer;
    private Project? _selectedProject;
    private Activity? _selectedActivity;
    private (int ProjectId, int ActivityId)? _initializedActivityIdentity;

    /// <summary>
    /// The current selection, which can be passed to components that accept an <see cref="IActivity"/>.
    /// </summary>
    public IActivity Value => new ActivitySelection(SelectedProjectId, SelectedActivityId);

    private sealed record ActivitySelection(int? ProjectId, int? ActivityId) : IActivity;

    public int? SelectedActivityId => KimaiServer.Enabled ? _selectedActivity?.Id : Activity?.ActivityId;
    public int? SelectedProjectId => KimaiServer.Enabled ? _selectedProject?.Id : Activity?.ParentProjectSummary.ProjectId;

    private string? CustomerInputStyle => _selectedCustomer == null
        ? null
        : $"--customer-logo: url('{_selectedCustomer.Logo}');";

    private static string GetCustomerDisplayText(Customer? customer) => customer?.Acronym ?? string.Empty;

    protected override async Task OnInitializedAsync()
    {
        if (KimaiServer.Enabled)
        {
            _customers = await KimaiServer.GetCustomersAsync();
            InitializeSelection();
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        (int ProjectId, int ActivityId)? activityIdentity = Activity == null
            ? null : (Activity.ParentProjectSummary.ProjectId, Activity.ActivityId);
        if (_initializedActivityIdentity != activityIdentity)
        {
            _initializedActivityIdentity = activityIdentity;
            InitializeSelection();
        }

        base.OnParametersSet();
    }

    private void InitializeSelection()
    {
        if (_customers == null || Activity == null)
        {
            return;
        }

        _selectedProject = _customers
            .SelectMany(customer => customer.Projects)
            .FirstOrDefault(project => project.Id == Activity.ParentProjectSummary.ProjectId);
        _selectedCustomer = _selectedProject?.Customer;
        _selectedActivity = _selectedProject?.Activities
            .FirstOrDefault(activity => activity.Id == Activity.ActivityId);
    }

    private async Task OnCustomerChangedAsync(Customer? customer)
    {
        _selectedCustomer = customer;
        _selectedProject = null;
        _selectedActivity = null;
        await SelectionChanged.InvokeAsync((SelectedProjectId, SelectedActivityId));
    }

    private async Task OnProjectChangedAsync(Project? project)
    {
        _selectedCustomer = project?.Customer ?? _selectedCustomer;
        _selectedProject = project;
        _selectedActivity = null;
        await SelectionChanged.InvokeAsync((SelectedProjectId, SelectedActivityId));
    }

    private async Task OnActivityChangedAsync(Activity? activity)
    {
        _selectedProject = activity?.Project ?? _selectedProject;
        _selectedCustomer = _selectedProject?.Customer ?? _selectedCustomer;
        _selectedActivity = activity;
        await SelectionChanged.InvokeAsync((SelectedProjectId, SelectedActivityId));
    }

    private Task<IEnumerable<Customer?>> SearchCustomerAsync(string? value, CancellationToken token)
    {
        var customers = _customers ?? Enumerable.Empty<Customer>();
        var matches = string.IsNullOrWhiteSpace(value)
            ? customers
            : customers.Where(customer => customer.Name.Contains(value, StringComparison.InvariantCultureIgnoreCase));

        return Task.FromResult(matches.Cast<Customer?>());
    }

    private Task<IEnumerable<Project?>> SearchProjectAsync(string? value, CancellationToken token)
    {
        var projects = _selectedCustomer?.Projects
                       ?? _customers?.SelectMany(customer => customer.Projects)
                       ?? [];
        var matches = string.IsNullOrWhiteSpace(value)
            ? projects
            : projects.Where(project => project.Name.Contains(value, StringComparison.InvariantCultureIgnoreCase));

        return Task.FromResult(matches.Cast<Project?>());
    }

    private Task<IEnumerable<Activity?>> SearchActivityAsync(string? value, CancellationToken token)
    {
        var activities = _selectedProject?.Activities ?? [];
        var matches = string.IsNullOrWhiteSpace(value)
            ? activities
            : activities.Where(activity => activity.Name.Contains(value, StringComparison.InvariantCultureIgnoreCase));

        return Task.FromResult(matches.Cast<Activity?>());
    }
}
