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

namespace Lucene.Analysis.Hunspell;
public class TestEscaped : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("escaped.aff", "escaped.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("/", "/");
        AssertStemsTo("works", "work");
        AssertStemsTo("work", "work");
        AssertStemsTo("R2/D2", "R2/D2", "R2/d2");
        AssertStemsTo("R2/D2s", "R2/D2");
        AssertStemsTo("N/A", "N/A");
        AssertStemsTo("N/As");
        AssertStemsTo("/", "/");
        AssertStemsTo("/a", "/a");
        AssertStemsTo("//");
    }
}