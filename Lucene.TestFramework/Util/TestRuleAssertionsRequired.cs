using J2N;

namespace Lucene.Tests.Util;

public class TestRuleAssertionsRequired : TestRule
{
    public override Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(@base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            CheckAssertionStatus();
            @base.Evaluate();
        }

        private readonly Statement @base;
        public AnonymousStatement(Statement @base)
        {
            this.@base = @base;
        }
    }

    // Make sure -ea matches -Dtests.asserts, to catch accidental mis-use:
    internal static void CheckAssertionStatus()
    {
        var assertsEnabled = Asserts.Enabled;
        if (assertsEnabled != LuceneTestCase.TEST_ASSERTS_ENABLED)
        {
            string msg = "Assertions mismatch: ";
            if (assertsEnabled)
            {
                msg += "-ea was specified";
            }
            else
            {
                msg += "-ea was not specified";
            }

            if (LuceneTestCase.TEST_ASSERTS_ENABLED)
            {
                msg += " but -Dtests.asserts=true";
            }
            else
            {
                msg += " but -Dtests.asserts=false";
            }

            DummySystem.err.Println(msg);
            throw new Exception(msg);
        }
    }
}
