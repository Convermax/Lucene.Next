namespace Lucene.Util;

[AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Class)]
public class IgnoreRandomChainsAttribute : System.Attribute
{
    public string reason { get; private init; }

    public IgnoreRandomChainsAttribute(string reason)
    {
        this.reason = reason;
    }
}
