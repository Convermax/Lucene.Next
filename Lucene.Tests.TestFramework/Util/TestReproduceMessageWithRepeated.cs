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

public class TestReproduceMessageWithRepeated : WithNestedTests
{
    public class Nested : AbstractNestedTest
    {
        [Fact]
        [Repeat(iterations: 10)]
        public virtual void TestMe()
        {
            throw new Exception("bad");
        }
    }

    public TestReproduceMessageWithRepeated() : base(true)
    {
    }

    [Fact]
    public virtual void TestRepeatedMessage()
    {
        TestReproduceMessage.CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".testMe");
    }

    private string RunAndReturnSyserr()
    {
        JUnitCore.RunClasses(typeof(Nested));
        return GetSysErr();
    }
}
