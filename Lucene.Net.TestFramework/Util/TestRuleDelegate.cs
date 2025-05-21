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
internal sealed class TestRuleDelegate<T> : TestRule
    where T: TestRule
{
    private AtomicReference<T> @delegate;
    private TestRuleDelegate(AtomicReference<T> @delegate)
    {
        this.@delegate = @delegate;
    }

    public override Statement Apply(Statement s, Description d)
    {
        return @delegate.Get().Apply(s, d);
    }

    internal static TestRuleDelegate<T> Of<T>(AtomicReference<T> @delegate)
        where T : TestRule
    {
        return new TestRuleDelegate<T>(@delegate);
    }
}