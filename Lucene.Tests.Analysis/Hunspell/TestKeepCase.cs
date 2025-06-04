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
public class TestKeepCase : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("keepcase.aff", "keepcase.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("Drink", "drink");
        AssertStemsTo("DRINK", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("Drinks", "drink");
        AssertStemsTo("DRINKS", "drink");
        AssertStemsTo("walk", "walk");
        AssertStemsTo("walks", "walk");
        AssertStemsTo("Walk", "walk");
        AssertStemsTo("Walks", "walk");
        AssertStemsTo("WALKS", "walk");
        AssertStemsTo("test", "test");
        AssertStemsTo("Test", "test");
        AssertStemsTo("TEST", "test");
        // dotted stems differ form "hunspell -s", but in a controversial way,
        // and most importantly stem presence is the same
        AssertStemsTo("baz.", "baz.");
        AssertStemsTo("Baz.", "baz.");
        AssertStemsTo("Quux.", "Quux.");
        AssertStemsTo("QUUX.", "Quux.");
        AssertStemsTo("Ways", "way", "ways");
        AssertStemsTo("WAYS", "way", "ways");
    }
}