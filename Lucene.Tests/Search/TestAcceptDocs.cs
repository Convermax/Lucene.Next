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

    /// <summary>
    /// A {@link BitSetIterator} that counts calls to {@link #nextDoc()}. It extends {@link
    /// BitSetIterator} rather than wrapping one so that the bulk {@link BitSetIterator#intoBitSet}
    /// implementation remains visible to callers.
    /// </summary>
    private class CountingBitSetIterator : BitSetIterator
    {
        internal int nextDocCalls;

        internal CountingBitSetIterator(Lucene.Util.BitSet bits, long cost) : base(bits, cost)
        {
        }

        public override int NextDoc()
        {
            nextDocCalls++;
            return base.NextDoc();
        }
    }

    /// <summary>
    /// Dense accept docs must be loaded through {@link DocIdSetIterator#intoBitSet}, which {@link
    /// BitSetIterator} implements by copying whole words, and only then be masked with live docs via
    /// {@link Bits#applyMask}. Filtering the iterator upfront would fall back to one {@link
    /// DocIdSetIterator#nextDoc()} call per matching doc. Both approaches return the same bits, so
    /// this can only be observed by counting calls on the source iterator.
    /// </summary>
    public virtual void TestDenseIteratorIsConsumedInBulkWhenSegmentHasDeletions()
    {
        int iters = AtLeast(20);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1024, 1 << 16);

            // Match every `step`th doc, so that the cost is always >= maxDoc >> 7 and AcceptDocs loads
            // matches into a FixedBitSet.
            FixedBitSet filter = new FixedBitSet(maxDoc);
            int step = TestUtil.NextInt(Random(), 1, 16);
            for (int doc = Random().NextInt(step); doc < maxDoc; doc += step)
            {
                filter.Set(doc);
            }

            int filterCardinality = filter.Cardinality();
            AssertTrue(filterCardinality >(maxDoc >> 7));

            // A segment that has deletions, ie. a non-null liveDocs: none, one, or many deleted docs.
            FixedBitSet liveDocs = new FixedBitSet(maxDoc);
            liveDocs.Set(0, maxDoc);
            int deleteCount = (Random().NextInt(3)) switch
            {
                0 => 0,
                1 => 1,
                _ => TestUtil.NextInt(Random(), 2, maxDoc)
            };
            for (int i = 0; i < deleteCount; ++i)
            {
                liveDocs.Clear(Random().NextInt(maxDoc));
            }

            CountingBitSetIterator iterator = new CountingBitSetIterator(filter, filterCardinality);
            int[] iteratorsPulled = new int[1];
            AcceptDocs acceptDocs = AcceptDocs.FromIteratorSupplier(() =>
            {
                iteratorsPulled[0]++;
                return iterator;
            }, liveDocs.AsReadOnlyBits(), maxDoc);

            Bits acceptBits = acceptDocs.Bits();

            // The bit set must be built from a single bulk pass over the source iterator.
            AssertEquals(1, iteratorsPulled[0]);
            AssertTrue("iterator was consumed one doc at a time: " + iterator.nextDocCalls + " nextDoc() calls for " + filterCardinality + " matching docs", iterator.nextDocCalls <= 2);

            // Loading in bulk must not change the result.
            FixedBitSet expected = filter.Clone();
            expected.And(liveDocs);
            AssertEquals(expected, acceptBits);
            AssertEquals(expected.Cardinality(), acceptDocs.Cost());
        }
    }

    /// <summary>
    /// The bits exposed by {@link AcceptDocs#bits()} are always the matches of the iterator
    /// intersected with live docs, on both sides of the {@code maxDoc >> 7} dense/sparse boundary and
    /// whatever the number of deleted docs.
    /// </summary>
    public virtual void TestRandomBitsAreMatchesIntersectedWithLiveDocs()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1, 5000);
            int threshold = maxDoc >> 7; // AcceptDocs' dense/sparse boundary

            int targetCardinality = (Random().NextInt(6)) switch
            {
                0 => 0,
                1 => Math.Max(0, threshold - 1),
                2 => threshold,
                3 => threshold + 1,
                4 => maxDoc,
                _ => TestUtil.NextInt(Random(), 0, maxDoc)
            };
            targetCardinality = Math.Min(targetCardinality, maxDoc);

            FixedBitSet filter = new FixedBitSet(maxDoc);
            for (int cardinality = 0; cardinality < targetCardinality;)
            {
                if (filter.GetAndSet(Random().NextInt(maxDoc)) == false)
                {
                    cardinality++;
                }
            }

            long cost = filter.Cardinality();

            // None, one or many deleted docs -- and sometimes a segment with no deletions at all.
            FixedBitSet liveDocs = new FixedBitSet(maxDoc);
            liveDocs.Set(0, maxDoc);
            Bits liveDocsBits;
            if (Random().NextInt(5) == 0)
            {
                liveDocsBits = null; // no deletions
            }
            else
            {
                int deleteCount = (Random().NextInt(3)) switch
                {
                    0 => 0,
                    1 => 1,
                    _ => TestUtil.NextInt(Random(), 1, maxDoc)
                };
                for (int i = 0; i < deleteCount; ++i)
                {
                    liveDocs.Clear(Random().NextInt(maxDoc));
                }

                liveDocsBits = liveDocs.AsReadOnlyBits();
            }

            FixedBitSet expected = filter.Clone();
            expected.And(liveDocs);

            // Half of the time, hide the fact that the source is a BitSetIterator behind a
            // FilterDocIdSetIterator, which uses the default impl of intoBitSet, so that the generic
            // path gets the same coverage as the optimized one.
            bool opaque = Random().NextBoolean();
            AcceptDocs acceptDocs = AcceptDocs.FromIteratorSupplier(() =>
            {
                DocIdSetIterator iterator = new BitSetIterator(filter, cost);
                return opaque ? new FilterDocIdSetIterator(iterator) : iterator;
            }, liveDocsBits, maxDoc);

            Bits acceptBits = acceptDocs.Bits();
            AssertEquals(maxDoc, acceptBits.Length());
            for (int doc = 0; doc < maxDoc; ++doc)
            {
                AssertEquals("doc=" + doc + " maxDoc=" + maxDoc + " cardinality=" + cost, expected.Get(doc), acceptBits.Get(doc));
            }

            AssertEquals(expected.Cardinality(), acceptDocs.Cost());
            if (acceptBits is FixedBitSet fixedBitSet)
            {
                AssertEquals(expected, fixedBitSet);
            }

            // The iterator must agree with the bits.
            DocIdSetIterator iterator = acceptDocs.GetEnumerator();
            for (int doc = expected.NextSetBit(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 1 >= maxDoc ? DocIdSetIterator.NO_MORE_DOCS : expected.NextSetBit(doc + 1))
            {
                AssertEquals(doc, iterator.NextDoc());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
        }
    }
}