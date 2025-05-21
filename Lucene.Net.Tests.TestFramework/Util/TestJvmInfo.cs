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
public class TestJvmInfo : RandomizedTest
{
    public virtual void TestEchoJvmInfo()
    {
        System.@out.Printf(Locale.ROOT, "This test runs with Java %s (%s, %s %s).%n", System.GetProperty("java.version"), System.GetProperty("java.vendor"), System.GetProperty("java.vm.name"), System.GetProperty("java.vm.version"));
    }
}