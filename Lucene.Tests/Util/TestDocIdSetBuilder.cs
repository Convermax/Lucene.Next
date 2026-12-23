using Lucene.Index;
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

namespace Lucene.Util;
public class TestDocIdSetBuilder : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        AssertEquals(null, new DocIdSetBuilder(1 + Random().NextInt(1000)).Build());
    }

    private void AssertEquals(DocIdSet d1, DocIdSet d2)
    {
        if (d1 == null)
        {
            if (d2 != null)
            {
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, d2.GetEnumerator().NextDoc());
            }
        }
        else if (d2 == null)
        {
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, d1.GetEnumerator().NextDoc());
        }
        else
        {
            DocIdSetIterator i1 = d1.GetEnumerator();
            DocIdSetIterator i2 = d2.GetEnumerator();
            for (int doc = i1.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = i1.NextDoc())
            {
                AssertEquals(doc, i2.NextDoc());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, i2.NextDoc());
        }
    }

    public virtual void TestSparse()
    {
        int maxDoc = 1000000 + Random().NextInt(1000000);
        DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
        int numIterators = 1 + Random().NextInt(10);
        FixedBitSet @ref = new FixedBitSet(maxDoc);
        for (int i = 0; i < numIterators; ++i)
        {
            int baseInc = 200000 + Random().NextInt(10000);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            for (int doc = Random().NextInt(100); doc < maxDoc; doc += baseInc + Random().NextInt(10000))
            {
                b.Add(doc);
                @ref.Set(doc);
            }

            builder.Add(b.Build().GetEnumerator());
        }

        DocIdSet result = builder.Build();
        AssertTrue(result is IntArrayDocIdSet);
        AssertEquals(new BitDocIdSet(@ref), result);
    }

    /// <summary>
    /// Doc IDs that are clustered in a small range of the doc ID space, in random order.
    /// </summary>
    public virtual void TestSparseClustered()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1 << 16, 1 << 26);
            // sometimes cross a boundary where a high byte of doc IDs changes
            int rangeStart = Random().NextBoolean() ? Random().NextInt(maxDoc) : Math.Max(0, (1 << TestUtil.NextInt(Random(), 8, 25)) - Random().NextInt(300));
            int rangeLength = Math.Min(maxDoc - rangeStart, 1 << TestUtil.NextInt(Random(), 0, Random().NextBoolean() ? 9 : 20));
            if (rangeStart >= maxDoc)
            {
                continue;
            }

            bool multiValued = Random().NextBoolean();
            // few enough doc IDs that the builder does not upgrade to a bit set, even with duplicates
            int numDocs = Math.Min((maxDoc >>> 7) / 4, TestUtil.NextInt(Random(), 1, 3000));
            DocIdSetBuilder builder = multiValued ? new DocIdSetBuilder(maxDoc) : new DocIdSetBuilder(maxDoc, numDocs, numDocs);
            FixedBitSet @ref = new FixedBitSet(maxDoc);
            int numAdded = 0;
            while (numAdded < numDocs)
            {
                int batchSize = TestUtil.NextInt(Random(), 1, numDocs - numAdded);
                DocIdSetBuilder.BulkAdder adder = builder.Grow(batchSize);
                for (int i = 0; i < batchSize; ++i)
                {
                    int doc = rangeStart + Random().NextInt(rangeLength);
                    if (multiValued == false && @ref.Get(doc))
                    {
                        // no duplicates allowed, take the next free doc ID
                        doc = @ref.NextClearBit(rangeStart);
                        if (doc >= rangeStart + rangeLength)
                        {
                            break;
                        }
                    }

                    adder.Add(doc);
                    @ref.Set(doc);
                }

                numAdded += batchSize;
            }

            DocIdSet result = builder.Build();
            AssertTrue(result is IntArrayDocIdSet);
            AssertEquals(new BitDocIdSet(@ref), result);
        }
    }

    public virtual void TestDense()
    {
        int maxDoc = 1000000 + Random().NextInt(1000000);
        DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
        int numIterators = 1 + Random().NextInt(10);
        FixedBitSet @ref = new FixedBitSet(maxDoc);
        for (int i = 0; i < numIterators; ++i)
        {
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            for (int doc = Random().NextInt(1000); doc < maxDoc; doc += 1 + Random().NextInt(100))
            {
                b.Add(doc);
                @ref.Set(doc);
            }

            builder.Add(b.Build().GetEnumerator());
        }

        DocIdSet result = builder.Build();
        AssertTrue(result is BitDocIdSet);
        AssertEquals(new BitDocIdSet(@ref), result);
    }

    public virtual void TestExpectMoreUpgradesToBitSet()
    {
        int maxDoc = 1 << 14;
        DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
        builder.Grow(1).Add(7);

        builder.ExpectMore((maxDoc >>> 7) + 1L);
        builder.Grow(1).Add(11);

        DocIdSet result = builder.Build();
        AssertTrue(result is BitDocIdSet);
        DocIdSetIterator iterator = result.GetEnumerator();
        AssertEquals(7, iterator.NextDoc());
        AssertEquals(11, iterator.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
        AssertEquals(2, iterator.Cost());
    }

    public virtual void TestRandom()
    {
        int maxDoc = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 1, 10000000) : TestUtil.NextInt(Random(), 1, 100000);
        for (int i = 1; i < maxDoc / 2; i <<= 1)
        {
            int numDocs = TestUtil.NextInt(Random(), 1, i);
            FixedBitSet docs = new FixedBitSet(maxDoc);
            int c = 0;
            while (c < numDocs)
            {
                int d = Random().NextInt(maxDoc);
                if (docs[d] == false)
                {
                    docs.Set(d);
                    c += 1;
                }
            }

            int[] array = new int[numDocs + Random().NextInt(100)];
            DocIdSetIterator it = new BitSetIterator(docs, 0L);
            int j = 0;
            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
            {
                array[j++] = doc;
            }

            AssertEquals(numDocs, j);
            // add some duplicates
            while (j < array.Length)
            {
                array[j++] = array[Random().NextInt(numDocs)];
            }

            // shuffle
            for (j = array.Length - 1; j >= 1; --j)
            {
                int k = Random().NextInt(j);
                int tmp = array[j];
                array[j] = array[k];
                array[k] = tmp;
            }

            // add docs out of order
            DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
            for (j = 0; j < array.Length;)
            {
                int l = TestUtil.NextInt(Random(), 1, array.Length - j);
                DocIdSetBuilder.BulkAdder adder = null;
                if (Usually())
                {
                    for (int k = 0, budget = 0; k < l; ++k)
                    {
                        if (budget == 0 || Rarely())
                        {
                            budget = TestUtil.NextInt(Random(), 1, l - k + 5);
                            adder = builder.Grow(budget);
                        }

                        adder.Add(array[j++]);
                        budget--;
                    }
                }
                else
                {
                    IntsRef intsRef = new IntsRef(array, j, l);
                    adder = builder.Grow(l);
                    adder.Add(intsRef);
                    j += l;
                }
            }

            DocIdSet expected = new BitDocIdSet(docs);
            DocIdSet actual = builder.Build();
            AssertEquals(expected, actual);
        }
    }

    public virtual void TestMisleadingDISICost()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1000, 10000);
        DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int i = 0; i < 10; ++i)
        {
            FixedBitSet docs = new FixedBitSet(maxDoc);
            int numDocs = Random().NextInt(maxDoc / 1000);
            for (int j = 0; j < numDocs; ++j)
            {
                docs.Set(Random().NextInt(maxDoc));
            }

            expected.Or(docs);
            // We provide a cost of 0 here to make sure the builder can deal with wrong costs
            builder.Add(new BitSetIterator(docs, 0L));
        }

        AssertEquals(new BitDocIdSet(expected), builder.Build());
    }

    public virtual void TestEmptyPoints()
    {
        PointValues values = new DummyPointValues(0, 0);
        DocIdSetBuilder builder = new DocIdSetBuilder(1, values);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
    }

    public virtual void TestLeverageStats()
    {
        // single-valued points
        PointValues values = new DummyPointValues(42, 42);
        DocIdSetBuilder builder = new DocIdSetBuilder(100, values);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertFalse(builder.multivalued);
        DocIdSetBuilder.BulkAdder adder = builder.Grow(2);
        adder.Add(5);
        adder.Add(7);
        DocIdSet set = builder.Build();
        AssertTrue(set is BitDocIdSet);
        AssertEquals(2, set.GetEnumerator().Cost());
        // multi-valued points
        values = new DummyPointValues(42, 63);
        builder = new DocIdSetBuilder(100, values);
        AssertEquals(1.5, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
        adder = builder.Grow(2);
        adder.Add(5);
        adder.Add(7);
        set = builder.Build();
        AssertTrue(set is BitDocIdSet);
        // it thinks the same doc was added twice
        AssertEquals(1, set.GetEnumerator().Cost());
        // incomplete stats
        values = new DummyPointValues(42, -1);
        builder = new DocIdSetBuilder(100, values);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
        values = new DummyPointValues(-1, 84);
        builder = new DocIdSetBuilder(100, values);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
        // single-valued terms
        Terms terms = new DummyTerms(42, 42);
        builder = new DocIdSetBuilder(100, terms);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertFalse(builder.multivalued);
        adder = builder.Grow(2);
        adder.Add(5);
        adder.Add(7);
        set = builder.Build();
        AssertTrue(set is BitDocIdSet);
        AssertEquals(2, set.GetEnumerator().Cost());
        // multi-valued terms
        terms = new DummyTerms(42, 63);
        builder = new DocIdSetBuilder(100, terms);
        AssertEquals(1.5, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
        adder = builder.Grow(2);
        adder.Add(5);
        adder.Add(7);
        set = builder.Build();
        AssertTrue(set is BitDocIdSet);
        // it thinks the same doc was added twice
        AssertEquals(1, set.GetEnumerator().Cost());
        // incomplete stats
        terms = new DummyTerms(42, -1);
        builder = new DocIdSetBuilder(100, terms);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
        terms = new DummyTerms(-1, 84);
        builder = new DocIdSetBuilder(100, terms);
        AssertEquals(1D, builder.numValuesPerDoc, 0D);
        AssertTrue(builder.multivalued);
    }

    public virtual void TestCostIsCorrectAfterBitsetUpgrade()
    {
        int maxDoc = 1000000;
        DocIdSetBuilder builder = new DocIdSetBuilder(maxDoc);
        // 1000000 >> 6 is greater than DocIdSetBuilder.threshold which is 1000000 >> 7
        for (int i = 0; i < 1000000 >> 6; ++i)
        {
            builder.Add(DocIdSetIterator.Range(i, i + 1));
        }

        DocIdSet result = builder.Build();
        AssertTrue(result is BitDocIdSet);
        AssertEquals(1000000 >> 6, result.GetEnumerator().Cost());
    }

    private class DummyTerms : Terms
    {
        private readonly int docCount;
        private readonly long numValues;
        internal DummyTerms(int docCount, long numValues)
        {
            this.docCount = docCount;
            this.numValues = numValues;
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            throw new NotSupportedException();
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override long GetSumTotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override long GetSumDocFreq()
        {
            return numValues;
        }

        public override int GetDocCount()
        {
            return docCount;
        }

        public override bool HasFreqs()
        {
            throw new NotSupportedException();
        }

        public override bool HasOffsets()
        {
            throw new NotSupportedException();
        }

        public override bool HasPositions()
        {
            throw new NotSupportedException();
        }

        public override bool HasPayloads()
        {
            throw new NotSupportedException();
        }
    }

    private class DummyPointValues : PointValues
    {
        private readonly int docCount;
        private readonly long numPoints;
        internal DummyPointValues(int docCount, long numPoints)
        {
            this.docCount = docCount;
            this.numPoints = numPoints;
        }

        public override Lucene.Index.PointValues.PointTree GetPointTree()
        {
            throw new NotSupportedException();
        }

        public override byte[] GetMinPackedValue()
        {
            throw new NotSupportedException();
        }

        public override byte[] GetMaxPackedValue()
        {
            throw new NotSupportedException();
        }

        public override int GetNumDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetNumIndexDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetBytesPerDimension()
        {
            throw new NotSupportedException();
        }

        public override long Size()
        {
            return numPoints;
        }

        public override int GetDocCount()
        {
            return docCount;
        }
    }
}