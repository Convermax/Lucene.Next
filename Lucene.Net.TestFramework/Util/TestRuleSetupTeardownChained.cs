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
    public virtual Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(this, @base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public void Evaluate()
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