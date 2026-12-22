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