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
                //this.pclass.testCaseThread = null;
                //this.pclass.testMethodName = null;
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