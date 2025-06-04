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
public class TestStrangeOvergeneration : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("strange-overgeneration.aff", "strange-overgeneration.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("btasty", "beer");
        AssertStemsTo("tasty");
        AssertStemsTo("yuck");
        AssertStemsTo("foo");
    }
}