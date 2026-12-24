using J2N;

namespace Lucene.Tests.Util;

public abstract class AbstractBeforeAfterRule : TestRule
{
    public override Statement Apply(Statement s, Description d)
    {
        return new AnonymousStatement(this, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            List<Exception> errors = new List<Exception>();
            try
            {
                this.pclass.Before();
                s.Evaluate();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            try
            {
                this.pclass.After();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            if (errors.Any())
            {
                throw new AggregateException(errors);
            }
        }

        private readonly AbstractBeforeAfterRule pclass;
        private readonly Statement s;
        public AnonymousStatement(AbstractBeforeAfterRule pclass, Statement s)
        {
            this.pclass = pclass;
            this.s = s;
        }
    }

    protected virtual void Before()
    {
    }

    protected virtual void After()
    {
    }
}
