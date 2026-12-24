using J2N;

namespace Lucene.Tests.Util;

internal sealed class CallbacksToRuleAdapter : TestRule
{
    private readonly BeforeAfterCallback callback;

    public CallbacksToRuleAdapter(BeforeAfterCallback callback)
    {
        this.callback = callback;
    }

    public BeforeAfterCallback Callback() => callback;

    public override Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(this, @base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            List<Exception> errors = new List<Exception>();
            try
            {
                pclass.Callback().Before();
                @base.Evaluate();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            try
            {
                pclass.Callback().After();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            MultipleFailureException.AssertEmpty(errors);
        }

        private readonly CallbacksToRuleAdapter pclass;
        private readonly Statement @base;
        public AnonymousStatement(CallbacksToRuleAdapter pclass, Statement @base)
        {
            this.pclass = pclass;
            this.@base = @base;
        }
    }
}
