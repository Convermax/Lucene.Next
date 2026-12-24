using Xunit;

namespace Lucene.Support;

public class Assume
{
    public static void AssumeFalse(string v1, bool v2)
    {
        Assert.SkipWhen(v2, v1);
    }

    public static void AssumeNotNull(string v, object value)
    {
        Assert.SkipWhen(value is null, v);
    }

    public static void AssumeTrue(bool v)
    {
        Assert.SkipUnless(v, "Assumption failed");
    }
}
