namespace Satori.Kimai.Models;

public sealed class ProjectUpdater(int value) : KimaiFieldUpdater("project", value)
{
    public new int Value { get; } = value;
}
