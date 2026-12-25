namespace Lucene.Tests.Util;

internal sealed class TestRuleThreadAndTestName : TestRule
{
    /// <summary>
    /// The thread executing the current test case.
    /// </summary>
    /// <remarks>@seeLuceneTestCase#isTestThread()</remarks>
    public volatile ThreadWrapper testCaseThread;
    /// <summary>
    /// Test method name.
    /// </summary>
    public volatile string testMethodName = "<unknown>";
    public override Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(this, description, @base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            try
            {
                ThreadWrapper current = Thread.CurrentThread;
                this.pclass.testCaseThread = current;
                this.pclass.testMethodName = description.GetMethodName();
                @base.Evaluate();
            }
            finally
            {
                // Java forgets both here. Our RuleChain runs the rules before the test, not around it, and each test has its own
            }
        }

        private readonly TestRuleThreadAndTestName pclass;
        private readonly Description description;
        private readonly Statement @base;
        public AnonymousStatement(TestRuleThreadAndTestName pclass, Description description, Statement @base)
        {
            this.pclass = pclass;
            this.description = description;
            this.@base = @base;
        }
    }
}
