namespace Satori.Kimai.Models;

public abstract class KimaiFieldUpdater(string fieldName, object value)
{
    public string FieldName { get; } = fieldName;
    public object Value { get; } = value;
}
