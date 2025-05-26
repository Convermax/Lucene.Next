using Org.Apache.Lucene.Tests.Search.Similarities;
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

namespace Org.Apache.Lucene.Search.Similarities;
public class TestBM25Similarity : BaseSimilarityTestCase
{
    public virtual void TestIllegalK1()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(Float.POSITIVE_INFINITY, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(-1, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(Float.NaN, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
    }

    public virtual void TestIllegalB()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, 2F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, -1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, Float.POSITIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, Float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
    }

    protected override Similarity GetSimilarity(Random random)
    {
        // term frequency normalization parameter k1
        float k1;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                k1 = 0;
                break;
            case 1:
                // tiny value
                k1 = float.MinValue;
                break;
            case 2:
                // maximum value
                // upper bounds on individual term's score is 43.262806 * (k1 + 1) * boost
                // we just limit the test to "reasonable" k1 values but don't enforce this anywhere.
                k1 = int.MaxValue;
                break;
            default:
                // random value
                k1 = int.MaxValue * random.NextFloat();
                break;
        }

        // length normalization parameter b [0 .. 1]
        float b;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                b = 0;
                break;
            case 1:
                // tiny value
                b = float.MinValue;
                break;
            case 2:
                // maximum value
                b = 1;
                break;
            default:
                // random value
                b = random.NextFloat();
                break;
        }

        return new BM25Similarity(k1, b);
    }
}