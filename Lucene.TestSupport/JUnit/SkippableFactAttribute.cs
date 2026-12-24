using Xunit;

namespace Lucene.Support;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = false)] // like @Ignore
public class SkippableFactAttribute : FactAttribute
{
    public SkippableFactAttribute(string? v = null)
    {
        Skip = v ?? "SkippableFact";
    }
}
