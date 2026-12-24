using J2N;

namespace Lucene.Tests.Util;

internal class TestRuleSetupTeardownChained : TestRule
{
    /// <summary>
    /// </summary>
    /// <remarks>@seeTestRuleSetupTeardownChained</remarks>
    public bool setupCalled;
    /// <summary>
    /// </summary>
    /// <remarks>@seeTestRuleSetupTeardownChained</remarks>
    public bool teardownCalled;
    public override Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(this, @base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            this.pclass.setupCalled = false;
            this.pclass.teardownCalled = false;
            @base.Evaluate();
            // I assume we don't want to check teardown chaining if something happens in the
            // test because this would obscure the original exception?
            if (!this.pclass.setupCalled)
            {
                DummyAssert.Fail("One of the overrides of setUp does not propagate the call.");
            }

            if (!this.pclass.teardownCalled)
            {
                DummyAssert.Fail("One of the overrides of tearDown does not propagate the call.");
            }
        }

        private readonly TestRuleSetupTeardownChained pclass;
        private readonly Statement @base;
        public AnonymousStatement(TestRuleSetupTeardownChained pclass, Statement @base)
        {
            this.pclass = pclass;
            this.@base = @base;
        }
    }
}
