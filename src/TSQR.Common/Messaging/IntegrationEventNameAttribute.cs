namespace TSQR.Common.Messaging;

/// <summary>
/// Stable contract name of an integration event, independent of the CLR type name.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class IntegrationEventNameAttribute : Attribute
{
    public IntegrationEventNameAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public string Name { get; }
}
