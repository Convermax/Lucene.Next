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
public class TestAlternateCasing : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("alternate-casing.aff", "alternate-casing.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("DRİNK", "drink");
        AssertStemsTo("DRINK");
        AssertStemsTo("drinki", "drink");
        AssertStemsTo("DRİNKİ", "drink");
        AssertStemsTo("DRİNKI");
        AssertStemsTo("DRINKI");
        AssertStemsTo("DRINKİ");
        AssertStemsTo("idrink", "drink");
        AssertStemsTo("İDRİNK", "drink");
        AssertStemsTo("IDRİNK");
        AssertStemsTo("IDRINK");
        AssertStemsTo("İDRINK");
        AssertStemsTo("idrinki", "drink");
        AssertStemsTo("İDRİNKİ", "drink");
        AssertStemsTo("rıver", "rıver");
        AssertStemsTo("RIVER", "rıver");
        AssertStemsTo("RİVER");
        AssertStemsTo("rıverı", "rıver");
        AssertStemsTo("RIVERI", "rıver");
        AssertStemsTo("RİVERI");
        AssertStemsTo("RİVERİ");
        AssertStemsTo("RIVERİ");
        AssertStemsTo("ırıver", "rıver");
        AssertStemsTo("IRIVER", "rıver");
        AssertStemsTo("IRİVER");
        AssertStemsTo("İRİVER");
        AssertStemsTo("İRIVER");
        AssertStemsTo("ırıverı", "rıver");
        AssertStemsTo("IRIVERI", "rıver");
        AssertStemsTo("Irıverı", "rıver");
    }
}