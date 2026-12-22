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

namespace Lucene.Search;
public class TestAcceptDocs : LuceneTestCase
{
    public virtual void TestValidation()
    {
        // iterator supplier must be non-null
        ExpectThrows(typeof(NullReferenceException), (() => AcceptDocs.FromIteratorSupplier(null, null, 1)));
        // iterator supplier may not produce null iterators
        ExpectThrows(typeof(NullReferenceException), (() => AcceptDocs.FromIteratorSupplier((() => null), null, 1).GetEnumerator()));
        // Bits length != maxDoc
        ExpectThrows(typeof(ArgumentException), (() => AcceptDocs.FromLiveDocs(new Bits.MatchNoBits(3), 4)));
    }

    public virtual void TestIteratorIgnoresDeletedDocs()
    {
        int maxDoc = 5;
        int deletedDoc = 3;
        FixedBitSet liveDocs = new FixedBitSet(maxDoc);
        liveDocs.Set(0, liveDocs.Length());
        liveDocs.Clear(deletedDoc);
        Bits liveDocsBits = liveDocs.AsReadOnlyBits();
        AcceptDocs bitsAcceptDocs = AcceptDocs.FromLiveDocs(liveDocsBits, maxDoc);
        AcceptDocs iteratorAcceptDocs = AcceptDocs.FromIteratorSupplier((() => DocIdSetIterator.All(maxDoc)), liveDocsBits, maxDoc);
        foreach (AcceptDocs acceptDocs in DummyArrays.AsList(bitsAcceptDocs, iteratorAcceptDocs))
        {
            Bits acceptBits = acceptDocs.Bits();
            AssertEquals(maxDoc, acceptBits.Length());
            for (int i = 0; i < maxDoc; ++i)
            {
                AssertEquals(i != deletedDoc, acceptBits[i]);
            }

            DocIdSetIterator iterator = acceptDocs.GetEnumerator();
            for (int i = 0; i < maxDoc; ++i)
            {
                if (i != deletedDoc)
                {
                    AssertEquals(i, iterator.NextDoc());
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
        }
    }

    public virtual void TestIteratorIsNew()
    {
        int maxDoc = 5;
        AcceptDocs bitsAcceptDocs = AcceptDocs.FromLiveDocs(null, maxDoc);
        AcceptDocs iteratorAcceptDocs = AcceptDocs.FromIteratorSupplier((() => DocIdSetIterator.All(maxDoc)), null, maxDoc);
        foreach (AcceptDocs acceptDocs in DummyArrays.AsList(bitsAcceptDocs, iteratorAcceptDocs))
        {
            DocIdSetIterator iterator = acceptDocs.GetEnumerator();
            AssertEquals(-1, iterator.DocID());
            iterator.NextDoc();
            iterator = acceptDocs.GetEnumerator();
            AssertEquals(-1, iterator.DocID());
            // Triggers lazy loading of matches into a bit set when created from an iterator
            acceptDocs.Bits();
            iterator = acceptDocs.GetEnumerator();
            AssertEquals(-1, iterator.DocID());
            iterator.NextDoc();
            iterator = acceptDocs.GetEnumerator();
            AssertEquals(-1, iterator.DocID());
        }
    }
}