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
public class TestNeedAffix : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("needaffix.aff", "needaffix.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("walk");
        AssertStemsTo("walks", "walk");
        AssertStemsTo("prewalk", "walk");
        AssertStemsTo("prewalks", "walk");
        AssertStemsTo("test");
        AssertStemsTo("pretest");
        AssertStemsTo("tests");
        AssertStemsTo("pretests");
    }
}