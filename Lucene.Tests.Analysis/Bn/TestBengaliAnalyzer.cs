using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Bn;
public class TestBengaliAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestResourcesAvailable()
    {
        new BengaliAnalyzer().Dispose();
    }

    public virtual void TestBasics()
    {
        Analyzer a = new BengaliAnalyzer();
        CheckOneTerm(a, "বাড়ী", "বার");
        CheckOneTerm(a, "বারী", "বার");
        a.Dispose();
    }

    /// <summary>
    /// test Digits
    /// </summary>
    public virtual void TestDigits()
    {
        BengaliAnalyzer a = new BengaliAnalyzer();
        CheckOneTerm(a, "১২৩৪৫৬৭৮৯০", "1234567890");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new BengaliAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}