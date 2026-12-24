namespace Lucene.Util;

/// <summary>
/// Annotation to not test a class or constructor with <c>TestRandomChains</c> integration test.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
[AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Class)]
public class IgnoreRandomChainsAttribute : System.Attribute
{
    /// <summary>
    /// A reason for ignoring should always be given.
    /// </summary>
    public string reason { get; private init; }

    public IgnoreRandomChainsAttribute(string reason)
    {
        this.reason = reason;
    }
}
