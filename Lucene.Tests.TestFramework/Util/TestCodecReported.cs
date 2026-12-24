using Lucene.Codecs;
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
using Result = Lucene.Support.Result;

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
            JUnitAssert.Fail();
        }
    }

    [Fact]
    public virtual void TestCorrectCodecReported()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        JUnitAssert.AssertEquals(1, r.GetFailureCount());
        JUnitAssert.AssertTrue(base.GetSysErr(), base.GetSysErr().Contains("codec=" + Nested1.codecName));
    }
}
