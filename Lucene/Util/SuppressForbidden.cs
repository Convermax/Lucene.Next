namespace Lucene.Util;

/// <summary>
/// Annotation to suppress forbidden-apis errors inside a whole class, a method, or a field.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
[AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Class)]
public class SuppressForbiddenAttribute : System.Attribute
{
    /// <summary>
    /// A reason for suppressing should always be given.
    /// </summary>
    public string Reason { get; private init; }

    public SuppressForbiddenAttribute(string reason)
    {
        this.Reason = reason;
    }
}
