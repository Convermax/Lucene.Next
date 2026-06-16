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

namespace Lucene.Search;
public class TestDocScoreEncoder : LuceneTestCase
{
    public virtual void TestRandom()
    {
        for (int i = 0; i < 1000; i++)
        {
            DoAssert(Float.IntBitsToFloat(Random().NextInt()), Random().NextInt(int.MaxValue), Float.IntBitsToFloat(Random().NextInt()), Random().NextInt(int.MaxValue));
        }
    }

    public virtual void TestSameDoc()
    {
        for (int i = 0; i < 1000; i++)
        {
            DoAssert(Float.IntBitsToFloat(Random().NextInt()), 1, Float.IntBitsToFloat(Random().NextInt()), 1);
        }
    }

    public virtual void TestSameScore()
    {
        for (int i = 0; i < 1000; i++)
        {
            DoAssert(1F, Random().NextInt(int.MaxValue), 1F, Random().NextInt(int.MaxValue));
        }
    }

    private void DoAssert(float score1, int doc1, float score2, int doc2)
    {
        if (Float.IsNaN(score1) || Float.IsNaN(score2))
        {
            return;
        }

        long code1 = DocScoreEncoder.Encode(doc1, score1);
        long code2 = DocScoreEncoder.Encode(doc2, score2);
        AssertEquals(doc1, DocScoreEncoder.DocId(code1));
        AssertEquals(doc2, DocScoreEncoder.DocId(code2));
        AssertEquals(score1, DocScoreEncoder.ToScore(code1), 0F);
        AssertEquals(score2, DocScoreEncoder.ToScore(code2), 0F);
        if (score1 < score2)
        {
            AssertTrue(code1 < code2);
        }
        else if (score1 > score2)
        {
            AssertTrue(code1 > code2);
        }
        else if (doc1 == doc2)
        {
            AssertEquals(code1, code2);
        }
        else
        {
            AssertEquals(code1 > code2, doc1 < doc2);
        }
    }
}