using Lucene.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene;
public class TestAssertions : LuceneTestCase
{
    internal class TestTokenStream1 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    internal sealed class TestTokenStream2 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    internal class TestTokenStream3 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    public virtual void TestTokenStreams()
    {
        new TestTokenStream1();
        new TestTokenStream2();
        // The port does not seal the methods that are final in Java, so TokenStream leaves this check out.
        if (typeof(TestTokenStream3).DesiredAssertionStatus())
        {
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                new TestTokenStream3();
            }));
        }
    }
}