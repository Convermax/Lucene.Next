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
public class TestDependencies : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("dependencies.aff", "dependencies.dic");
    }

    public virtual void TestDependencies()
    {
        AssertStemsTo("drink", "drink", "drink");
        AssertStemsTo("drinks", "drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("drinkables", "drink");
        AssertStemsTo("undrinkable", "drink");
        AssertStemsTo("undrinkables", "drink");
        AssertStemsTo("undrink");
        AssertStemsTo("undrinks");
        AssertStemsTo("hydration", "hydrate");
        AssertStemsTo("dehydrate", "hydrate");
        AssertStemsTo("dehydration", "hydrate");
        AssertStemsTo("calorie", "calorie", "calorie");
        AssertStemsTo("calories", "calorie");
    }
}