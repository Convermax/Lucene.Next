using Lucene.Index;
using Lucene.Util;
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
public class TestSkipBlockRangeIterator : BaseDocValuesSkipperTests
{
    public virtual void TestSkipBlockRangeIteratorImpl()
    {
        DocValuesSkipper skipper = DocValuesSkipper(10, 20, true);
        SkipBlockRangeIterator it = new SkipBlockRangeIterator(skipper, 10, 20);
        AssertEquals(0, it.NextDoc());
        // Level-1 block [0,127] is dense and in range: docIDRunEnd expands
        AssertEquals(128, it.DocIDRunEnd());
        AssertEquals(100, it.Advance(100));
        AssertEquals(512, it.Advance(300));
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, it.GetMatch());
        AssertEquals(576, it.DocIDRunEnd());
        // Block [1024,1087] is dense YES, but level-1 [1024,1151] is sparse: can't expand
        AssertEquals(1024, it.Advance(1024));
        AssertEquals(1088, it.DocIDRunEnd());
        AssertEquals(1100, it.Advance(1100));
        AssertEquals(SkipBlockRangeIterator.Match.YES_IF_PRESENT, it.GetMatch());
        AssertEquals(1152, it.DocIDRunEnd());
        AssertEquals(1536, it.Advance(1500));
        AssertEquals(SkipBlockRangeIterator.Match.MAYBE, it.GetMatch());
        AssertEquals(1600, it.DocIDRunEnd());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(2050));
    }

    public virtual void TestIntoBitSet()
    {
        DocValuesSkipper skipper = DocValuesSkipper(10, 20, true);
        SkipBlockRangeIterator it = new SkipBlockRangeIterator(skipper, 10, 20);
        AssertEquals(512, it.Advance(300));
        FixedBitSet bitSet = new FixedBitSet(2048);
        it.IntoBitSet(1500, bitSet, 512);
        FixedBitSet expected = new FixedBitSet(2048);
        expected.Set(0, 640);
        AssertEquals(expected, bitSet);
    }

    public virtual void TestCost()
    {
        DocValuesSkipper skipper = DocValuesSkipper(1, 30, Random().NextBoolean());
        SkipBlockRangeIterator it = new SkipBlockRangeIterator(skipper, 1, 30);
        AssertEquals(DENSE_END + (MAX_DOC - DENSE_END) / 2, it.Cost());
    }
}