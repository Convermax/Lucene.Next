using J2N;

namespace Lucene.Tests.Util;

public sealed class TestRuleIgnoreAfterMaxFailures : TestRule
{
    /// <summary>
    /// Maximum failures. Package scope for tests.
    /// </summary>
    internal int maxFailures;
    /// <summary>
    /// </summary>
    /// <param name = "maxFailures">The number of failures after which all tests are ignored. Must be greater or
    ///     equal 1.</param>
    public TestRuleIgnoreAfterMaxFailures(int maxFailures)
    {
        DummyAssert.AssertTrue("maxFailures must be >= 1: " + maxFailures, maxFailures >= 1);
        this.maxFailures = maxFailures;
    }

    public override Statement Apply(Statement s, Description d)
    {
        return new AnonymousStatement(this, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            int failuresSoFar = FailureMarker.GetFailures();
            if (failuresSoFar >= this.pclass.maxFailures)
            {
                RandomizedTest.AssumeTrue("Ignored, failures limit reached (" + failuresSoFar + " >= " + this.pclass.maxFailures + ").", false);
            }

            s.Evaluate();
        }

        private readonly TestRuleIgnoreAfterMaxFailures pclass;
        private readonly Statement s;
        public AnonymousStatement(TestRuleIgnoreAfterMaxFailures pclass, Statement s)
        {
            this.pclass = pclass;
            this.s = s;
        }
    }
}
