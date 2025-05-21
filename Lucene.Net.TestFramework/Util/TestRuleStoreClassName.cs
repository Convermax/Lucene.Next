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
public class TestRuleStoreClassName : TestRule
{
    private volatile Description description;
    public virtual Statement Apply(Statement s, Description d)
    {
        if (!d.IsSuite())
        {
            throw new ArgumentException("This is a @ClassRule (applies to suites only).");
        }

        return new AnonymousStatement(this, d, s);
    }

    private sealed class AnonymousStatement : Statement
    {
        public void Evaluate()
        {
            try
            {
                this.pclass.description = d;
                s.Evaluate();
            }
            finally
            {
                this.pclass.description = null;
            }
        }

        private readonly TestRuleStoreClassName pclass;
        private readonly Description d;
        private readonly Statement s;
        public AnonymousStatement(TestRuleStoreClassName pclass, Description d, Statement s)
        {
            this.pclass = pclass;
            this.d = d;
            this.s = s;
        }
    }

    /// <summary>
    /// Returns the test class currently executing in this rule.
    /// </summary>
    public virtual Type GetTestClass()
    {
        Description localDescription = description;
        if (localDescription == null)
        {
            throw new Exception("The rule is not currently executing.");
        }

        return localDescription.GetTestClass();
    }
}