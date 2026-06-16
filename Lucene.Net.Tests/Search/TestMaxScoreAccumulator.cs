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
public class TestMaxScoreAccumulator : LuceneTestCase
{
    public virtual void TestSimple()
    {
        MaxScoreAccumulator acc = new MaxScoreAccumulator();
        acc.Accumulate(DocScoreEncoder.Encode(0, 0F));
        AssertEquals(0F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(0, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(10, 0F));
        AssertEquals(0F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(0, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(100, 1000F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(100, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(1000, 5F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(100, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(99, 1000F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(99, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(1000, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(1000, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(10, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(10, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(100, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(10, DocScoreEncoder.DocId(acc.GetRaw()), 0);
    }
}