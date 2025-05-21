using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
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