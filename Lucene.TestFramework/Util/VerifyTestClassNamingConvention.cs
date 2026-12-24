using System.Text.RegularExpressions;
using J2N;

namespace Lucene.Tests.Util;

public class VerifyTestClassNamingConvention : AbstractBeforeAfterRule
{
    private readonly string packagePrefix;
    private readonly Regex namingConvention;
    public VerifyTestClassNamingConvention(string packagePrefix, Regex namingConvention)
    {
        this.packagePrefix = packagePrefix;
        this.namingConvention = namingConvention;
    }

    protected override void Before()
    {
        if (TestRuleIgnoreTestSuites.IsRunningNested())
        {
            // Ignore nested test suites that test the test framework itself.
            return;
        }

        Check(RandomizedContext.Current().GetTargetClass());
    }

    public virtual void Check(Type clazz)
    {
        string suiteName = clazz.GetName();
        Matcher matcher = namingConvention.Matcher(suiteName);
        if (suiteName.StartsWith(packagePrefix, StringComparison.Ordinal) && !matcher.Matches())
        {
            throw new InvalidOperationException(packagePrefix + " suite must follow " + namingConvention + " naming convention: " + suiteName);
        }
    }
}
