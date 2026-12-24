using J2N;

namespace Lucene.Tests.Util;

public sealed class TestRuleIgnoreTestSuites : TestRule
{
    /// <summary>
    /// Marker interface for nested suites that should be ignored if executed in stand-alone mode.
    /// </summary>
    public interface NestedTestSuite
    {
    }

    /// <summary>
    /// A boolean system property indicating nested suites should be executed normally.
    /// </summary>
    public static readonly string PROPERTY_RUN_NESTED = "tests.runnested";
    public override Statement Apply(Statement s, Description d)
    {
        return new AnonymousStatement(d, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            if (typeof(NestedTestSuite).IsAssignableFrom(d.GetTestClass()))
            {
                LuceneTestCase.AssumeTrue("Nested suite class ignored (started as stand-alone).", IsRunningNested());
            }

            s.Evaluate();
        }

        private readonly Description d;
        private readonly Statement s;
        public AnonymousStatement(Description d, Statement s)
        {
            this.d = d;
            this.s = s;
        }
    }

    /// <summary>
    /// Check if a suite class is running as a nested test.
    /// </summary>
    public static bool IsRunningNested()
    {
        return DummySystem.GetBoolean(PROPERTY_RUN_NESTED);
    }
}
