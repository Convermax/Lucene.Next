using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search.Comparators;
public class TestUpdateableDocIdSetIterator : LuceneTestCase
{
    public virtual void TestNextDoc()
    {
        UpdateableDocIdSetIterator iterator = new UpdateableDocIdSetIterator();
        iterator.Update(DocIdSetIterator.Range(10, 20));
        AssertEquals(10, iterator.NextDoc());
        iterator.Update(DocIdSetIterator.Range(10, 12));
        AssertEquals(11, iterator.NextDoc());
        DocIdSetIterator @in = DocIdSetIterator.Range(10, 15);
        @in.Advance(14);
        iterator.Update(@in);
        AssertEquals(14, iterator.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
    }

    public virtual void TestAdvance()
    {
        UpdateableDocIdSetIterator iterator = new UpdateableDocIdSetIterator();
        iterator.Update(DocIdSetIterator.Range(10, 20));
        AssertEquals(12, iterator.Advance(12));
        iterator.Update(DocIdSetIterator.Range(10, 15));
        AssertEquals(13, iterator.Advance(13));
        DocIdSetIterator @in = DocIdSetIterator.Range(10, 20);
        @in.Advance(15);
        iterator.Update(@in);
        AssertEquals(15, iterator.Advance(15));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.Advance(20));
    }

    public virtual void TestIntoBitSet()
    {
        UpdateableDocIdSetIterator iterator = new UpdateableDocIdSetIterator();
        iterator.Update(DocIdSetIterator.Range(10, 18));
        AssertEquals(10, iterator.NextDoc());
        FixedBitSet bitSet = new FixedBitSet(100);
        iterator.IntoBitSet(15, bitSet, 5);
        AssertEquals(15, iterator.DocID());
        FixedBitSet expected = new FixedBitSet(100);
        expected.Set(5, 10);
        AssertEquals(expected, bitSet);
        iterator.Update(DocIdSetIterator.Range(12, 25));
        bitSet.Clear();
        iterator.IntoBitSet(20, bitSet, 8);
        AssertEquals(20, iterator.DocID());
        expected.Clear();
        expected.Set(7, 12);
        AssertEquals(expected, bitSet);
        DocIdSetIterator @in = DocIdSetIterator.Range(15, 25);
        @in.Advance(23);
        iterator.Update(@in);
        bitSet.Clear();
        iterator.IntoBitSet(30, bitSet, 10);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.DocID());
        expected.Clear();
        expected.Set(13, 15);
        AssertEquals(expected, bitSet);
    }

    public virtual void TestDocIDRunEnd()
    {
        UpdateableDocIdSetIterator iterator = new UpdateableDocIdSetIterator();
        iterator.Update(DocIdSetIterator.Range(10, 18));
        AssertEquals(10, iterator.NextDoc());
        AssertEquals(18, iterator.DocIDRunEnd());
        // no side effect
        AssertEquals(10, iterator.DocID());
        iterator.Update(DocIdSetIterator.Range(8, 25));
        AssertEquals(25, iterator.DocIDRunEnd());
        // no side effect
        AssertEquals(10, iterator.DocID());
        DocIdSetIterator @in = DocIdSetIterator.Range(5, 25);
        @in.Advance(12);
        iterator.Update(@in);
        AssertEquals(11, iterator.DocIDRunEnd());
        // no side effect
        AssertEquals(10, iterator.DocID());
        AssertEquals(12, iterator.NextDoc());
    }
}