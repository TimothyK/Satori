namespace Satori.Kimai.Models;

public sealed class ActivityUpdater(int value) : KimaiFieldUpdater("activity", value)
{
    public new int Value { get; } = value;
}
