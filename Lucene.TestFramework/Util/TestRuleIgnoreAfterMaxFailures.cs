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