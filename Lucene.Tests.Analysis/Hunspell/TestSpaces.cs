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
public class TestSpaces : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("spaces.aff", "spaces.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("four", "four");
        AssertStemsTo("fours", "four");
        AssertStemsTo("five", "five");
        AssertStemsTo("forty four", "forty four");
        AssertStemsTo("forty fours", "forty four");
        AssertStemsTo("forty five", "forty five");
        AssertStemsTo("fifty", "50");
        AssertStemsTo("fiftys", "50");
        AssertStemsTo("sixty", "60");
        AssertStemsTo("sixty four", "64");
        AssertStemsTo("fifty four", "54");
        AssertStemsTo("fifty fours", "54");
    }
}