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
public sealed class TestRuleMarkFailure : TestRule, BeforeAfterCallback, SuiteFailureState
{
    private readonly TestRuleMarkFailure[] chained;
    private volatile bool failures;
    public TestRuleMarkFailure(params TestRuleMarkFailure[] chained)
    {
        this.chained = chained;
    }

    public void Before()
    {
        Reset();
    }

    public override Statement Apply(Statement s, Description d)
    {
        return new AnonymousStatement(this, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public override void Evaluate()
        {
            this.pclass.Reset();
            try
            {
                s.Evaluate();
            }
            catch (Exception t)
            {
                if (!IsAssumption(t))
                {
                    this.pclass.MarkFailed();
                }

                throw;
            }
        }

        private readonly TestRuleMarkFailure pclass;
        private readonly Statement s;
        public AnonymousStatement(TestRuleMarkFailure pclass, Statement s)
        {
            this.pclass = pclass;
            this.s = s;
        }
    }

    /// <summary>
    /// Is a given exception (or a MultipleFailureException) an {@link AssumptionViolatedException}?
    /// </summary>
    public static bool IsAssumption(Exception t)
    {
        foreach (Exception t2 in ExpandFromMultiple(t))
        {
            if (!(t2 is AssumptionViolatedException || t2 is Xunit.Sdk.SkipException))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Expand from multi-exception wrappers.
    /// </summary>
    private static IList<Exception> ExpandFromMultiple(Exception t)
    {
        return ExpandFromMultiple(t, new List<Exception>());
    }

    /// <summary>
    /// Internal recursive routine.
    /// </summary>
    private static IList<Exception> ExpandFromMultiple(Exception t, IList<Exception> list)
    {
        if (t is AggregateException)
        {
            foreach (Exception sub in ((AggregateException)(t)).InnerExceptions)
            {
                ExpandFromMultiple(sub, list);
            }
        }
        else
        {
            list.Add(t);
        }

        return list;
    }

    /// <summary>
    /// Taints this object and any chained as having failures.
    /// </summary>
    public void MarkFailed()
    {
        failures = true;
        foreach (TestRuleMarkFailure next in chained)
        {
            next.MarkFailed();
        }
    }

    /// <summary>
    /// Check if this object had any marked failures.
    /// </summary>
    public bool HadFailures()
    {
        return failures;
    }

    /// <summary>
    /// Check if this object was successful (the opposite of {@link #hadFailures()}).
    /// </summary>
    public bool WasSuccessful()
    {
        return !HadFailures();
    }

    private void Reset()
    {
        failures = false;
    }
}