using Lucene.Codecs;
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
using Result = Special.Result;

namespace Lucene.Tests.Util;

public class TestCodecReported : WithNestedTests
{
    public TestCodecReported() : base(true)
    {
    }

    public class Nested1 : WithNestedTests.AbstractNestedTest
    {
        public static string codecName;
        public virtual void TestDummy()
        {
            codecName = Codec.GetDefault().GetName();
            DummyAssert.Fail();
        }
    }

    [Fact]
    public virtual void TestCorrectCodecReported()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        DummyAssert.AssertEquals(1, r.GetFailureCount());
        DummyAssert.AssertTrue(base.GetSysErr(), base.GetSysErr().Contains("codec=" + Nested1.codecName));
    }
}
