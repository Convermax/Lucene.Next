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
public class TestJvmInfo : RandomizedTest
{
    [Test]
    public virtual void TestEchoJvmInfo()
    {
        DummySystem.@out.Printf(Locale.ROOT, "This test runs with Java %s (%s, %s %s).%n", DummySystem.GetProperty("java.version"), DummySystem.GetProperty("java.vendor"), DummySystem.GetProperty("java.vm.name"), DummySystem.GetProperty("java.vm.version"));
    }
}