namespace Satori.Kimai.Models;

public sealed class DescriptionUpdater(string value) : KimaiFieldUpdater("description", value)
{
    public new string Value { get; } = value;
}
