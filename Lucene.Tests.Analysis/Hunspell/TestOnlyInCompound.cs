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
public class TestOnlyInCompound : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("onlyincompound.aff", "onlyincompound.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("drinked");
        AssertStemsTo("predrink");
        AssertStemsTo("predrinked");
        AssertStemsTo("walk");
    }
}