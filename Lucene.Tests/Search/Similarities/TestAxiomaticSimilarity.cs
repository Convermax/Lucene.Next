using Lucene.Tests.Util;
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

namespace Lucene.Search.Similarities;
public class TestAxiomaticSimilarity : LuceneTestCase
{
    public virtual void TestIllegalS()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(float.PositiveInfinity, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(-1, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(float.NaN, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
    }

    public virtual void TestIllegalK()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, 2F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, -1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
    }

    public virtual void TestIllegalQL()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF3EXP(0.35F, -1);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal query length value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, int.MaxValue + 1f);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
    }
}