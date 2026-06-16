using Lucene.Search;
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

namespace Lucene.Index;
public class TestDocsWithFieldSet : LuceneTestCase
{
    public virtual void TestDense()
    {
        DocsWithFieldSet set = new DocsWithFieldSet();
        DocIdSetIterator it = set.GetEnumerator();
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        set.Add(0);
        it = set.GetEnumerator();
        AssertEquals(0, it.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        long ramBytesUsed = set.RamBytesUsed();
        for (int i = 1; i < 1000; ++i)
        {
            set.Add(i);
        }

        AssertEquals(ramBytesUsed, set.RamBytesUsed());
        it = set.GetEnumerator();
        for (int i = 0; i < 1000; ++i)
        {
            AssertEquals(i, it.NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
    }

    public virtual void TestSparse()
    {
        DocsWithFieldSet set = new DocsWithFieldSet();
        int doc = Random().NextInt(10000);
        set.Add(doc);
        DocIdSetIterator it = set.GetEnumerator();
        AssertEquals(doc, it.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        int doc2 = doc + TestUtil.NextInt(Random(), 1, 100);
        set.Add(doc2);
        it = set.GetEnumerator();
        AssertEquals(doc, it.NextDoc());
        AssertEquals(doc2, it.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
    }

    public virtual void TestAddRange()
    {
        DocsWithFieldSet set = new DocsWithFieldSet();
        set.AddRange(0, 5);
        AssertEquals(5, set.Cardinality());
        DocIdSetIterator it = set.GetEnumerator();
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(i, it.NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        set.AddRange(10, 13);
        AssertEquals(8, set.Cardinality());
        it = set.GetEnumerator();
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(i, it.NextDoc());
        }

        for (int i = 10; i < 13; i++)
        {
            AssertEquals(i, it.NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
    }

    /// <summary>
    /// Empty ranges must be no-ops and must not regress lastDocId.
    /// </summary>
    public virtual void TestAddRangeEmpty()
    {
        DocsWithFieldSet set = new DocsWithFieldSet();
        set.AddRange(0, 0);
        AssertEquals(0, set.Cardinality());
        set.AddRange(0, 5);
        AssertEquals(5, set.Cardinality());
        // Empty range starting past lastDocId must not regress state, and a subsequent add must still
        // be ordered relative to the original lastDocId (4), not the empty range's nominal end.
        set.AddRange(10, 10);
        AssertEquals(5, set.Cardinality());
        set.Add(5);
        AssertEquals(6, set.Cardinality());
        DocIdSetIterator it = set.GetEnumerator();
        for (int i = 0; i < 6; i++)
        {
            AssertEquals(i, it.NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
    }

    public virtual void TestAddRangeRejectsInverted()
    {
        DocsWithFieldSet set = new DocsWithFieldSet();
        ExpectThrows(typeof(ArgumentException), (() => set.AddRange(5, 3)));
    }

    public virtual void TestDenseThenSparse()
    {
        int denseCount = Random().NextInt(10000);
        int nextDoc = denseCount + Random().NextInt(10000);
        DocsWithFieldSet set = new DocsWithFieldSet();
        for (int i = 0; i < denseCount; ++i)
        {
            set.Add(i);
        }

        set.Add(nextDoc);
        DocIdSetIterator it = set.GetEnumerator();
        for (int i = 0; i < denseCount; ++i)
        {
            AssertEquals(i, it.NextDoc());
        }

        AssertEquals(nextDoc, it.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
    }
}