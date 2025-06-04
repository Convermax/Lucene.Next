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

namespace Lucene.Tests.Util;
record CallbacksToRuleAdapter(BeforeAfterCallback callback) : TestRule
{
    public virtual Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(@base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public void Evaluate()
        {
            List<Exception> errors = new List();
            try
            {
                Callback().Before();
                @base.Evaluate();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            try
            {
                Callback().After();
            }
            catch (Exception t)
            {
                errors.Add(t);
            }

            MultipleFailureException.AssertEmpty(errors);
        }

        private readonly Statement @base;
        public AnonymousStatement(Statement @base)
        {
            this.@base = @base;
        }
    }
}