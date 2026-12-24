namespace Lucene.Util;

[AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Class)]
public class SuppressForbiddenAttribute : System.Attribute
{
    public string reason { get; private init; }

    public SuppressForbiddenAttribute(string reason)
    {
        this.reason = reason;
    }
}
