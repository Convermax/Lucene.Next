using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Util;
internal abstract class AbstractBeforeAfterRule : TestRule
{
    public virtual Statement Apply(Statement s, Description d)
    {
        return new AnonymousStatement(this, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public void Evaluate()
        {
            List<Exception> errors = new List();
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

            MultipleFailureException.AssertEmpty(errors);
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