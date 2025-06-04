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
public class TestCheckSharpS : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("checksharps.aff", "checksharps.dic");
    }

    public virtual void TestSharpS()
    {
        AssertStemsTo("Müßig", "müßig");
        AssertStemsTo("MÜSSIG", "müßig");
        AssertStemsTo("Müssig");
        AssertStemsTo("PROZESSIONSSTRASSE", "Prozessionsstraße");
    }
}