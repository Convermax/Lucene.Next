using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Lucene90;
public class TestLucene90DocValuesFormatVariableSkipInterval : BaseDocValuesFormatTestCase
{
    protected override Codec GetCodec()
    {
        // small interval size to test with many intervals
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(Random().NextInt(4, 16)));
    }

    public virtual void TestSkipIndexIntervalSize()
    {
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene90DocValuesFormat(Random().NextInt(int.MinValue, 2))));
        AssertTrue(ex.GetMessage().Contains("skipIndexIntervalSize must be > 1"));
    }

    public virtual void TestSkipperAllEqualValue()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        using (Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("dv", 0L));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                skipper.Advance(0);
                AssertEquals(0L, skipper.MinValue(0));
                AssertEquals(0L, skipper.MaxValue(0));
                AssertEquals(numDocs, skipper.DocCount(0));
                skipper.Advance(skipper.MaxDocID(0) + 1);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    // break on different value
    public virtual void TestSkipperFewValuesSorted()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        bool reverse = Random().NextBoolean();
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, reverse)));
        using (Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int intervals = Random().NextInt(2, 10);
            int[] numDocs = new int[intervals];
            for (int i = 0; i < intervals; i++)
            {
                numDocs[i] = Random().NextInt(10) + 16;
                for (int j = 0; j < numDocs[i]; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("dv", i));
                    writer.AddDocument(doc);
                }
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(DummyArrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                if (reverse)
                {
                    for (int i = intervals - 1; i >= 0; i--)
                    {
                        AssertEquals(i, skipper.MinValue(0));
                        AssertEquals(i, skipper.MaxValue(0));
                        AssertEquals(numDocs[i], skipper.DocCount(0));
                        skipper.Advance(skipper.MaxDocID(0) + 1);
                    }
                }
                else
                {
                    for (int i = 0; i < intervals; i++)
                    {
                        AssertEquals(i, skipper.MinValue(0));
                        AssertEquals(i, skipper.MaxValue(0));
                        AssertEquals(numDocs[i], skipper.DocCount(0));
                        skipper.Advance(skipper.MaxDocID(0) + 1);
                    }
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    public virtual void TestNumericValuesFromSkipper()
    {
        DoTestValuesFromSkipper(new SortField("dv", SortField.Type.LONG), v => NumericDocValuesField.IndexedField("dv", v), leaf =>
        {
            NumericDocValues values = leaf.GetNumericDocValues("dv");
            AssertEquals("SkipperNumericDocValues", values.GetType().GetSimpleName());
            return DocValues.Singleton(values);
        });
    }

    public virtual void TestSortedNumericValuesFromSkipper()
    {
        DoTestValuesFromSkipper(new SortedNumericSortField("dv", SortField.Type.LONG), v => SortedNumericDocValuesField.IndexedField("dv", v), leaf => leaf.GetSortedNumericDocValues("dv"));
    }

    public virtual void TestSortedValuesFromSkipper()
    {
        DoTestValuesFromSkipper(new SortField("dv", SortField.Type.STRING), v => SortedDocValuesField.IndexedField("dv", ToBytes(v)), leaf => OrdsAsValues(DocValues.Singleton(leaf.GetSortedDocValues("dv"))));
    }

    public virtual void TestSortedSetValuesFromSkipper()
    {
        DoTestValuesFromSkipper(new SortedSetSortField("dv", false), v => SortedSetDocValuesField.IndexedField("dv", ToBytes(v)), leaf => OrdsAsValues(leaf.GetSortedSetDocValues("dv")));
    }

    private static BytesRef ToBytes(long v)
    {
        return new BytesRef(String.Format(Locale.ROOT, "{0:D5}", v));
    }

    /// <summary>
    /// Exposes ordinals as values, which match the indexed values since they are dense from 0.
    /// </summary>
    private static SortedNumericDocValues OrdsAsValues(SortedSetDocValues sortedSet)
    {
        SortedDocValues sorted = DocValues.UnwrapSingleton(sortedSet);
        AssertNotNull(sorted);
        return DocValues.Singleton(new AnonymousNumericDocValues(sorted));
    }

    private sealed class AnonymousNumericDocValues(SortedDocValues sorted) : NumericDocValues
    {
        public override long LongValue()
        {
            return sorted.OrdValue();
        }

        public override bool AdvanceExact(int target)
        {
            return sorted.AdvanceExact(target);
        }

        public override int DocID()
        {
            return sorted.DocID();
        }

        public override int NextDoc()
        {
            return sorted.NextDoc();
        }

        public override int Advance(int target)
        {
            return sorted.Advance(target);
        }

        public override long Cost()
        {
            return sorted.Cost();
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            sorted.OrdinalRangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }
    }

    private delegate SortedNumericDocValues ValuesSupplier(LeafReader leaf);

    /// <summary>
    /// Indexes runs of equal values that are longer than the skip index interval, in index sort order
    /// so that every skip index interval holds a single value.
    /// </summary>
    private void DoTestValuesFromSkipper(SortField sortField, LongFunction<Lucene.Document.Field> fieldFactory, ValuesSupplier valuesSupplier)
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(sortField));
        using (Lucene.Store.Directory directory = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            int numValues = Random().NextInt(2, 20);
            IList<long> docValues = new List<long>();
            for (int i = 0; i < numValues; i++)
            {
                int runLength = Random().NextInt(16, 200);
                for (int j = 0; j < runLength; j++)
                {
                    docValues.Add((long)i);
                }
            }

            Collections.Shuffle(docValues, Random());
            foreach (long v in docValues)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(fieldFactory(v));
                writer.AddDocument(doc);
                if (Random().NextInt(100) == 0)
                {
                    writer.Commit();
                }
            }

            writer.ForceMerge(1);
            Collections.Sort(docValues);
            int maxDoc = docValues.Count;
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                LeafReader leaf = GetOnlyLeafReader(reader);

                // sequential iteration
                SortedNumericDocValues values = valuesSupplier(leaf);
                for (int doc = 0; doc < maxDoc; doc++)
                {
                    AssertEquals(doc, values.NextDoc());
                    AssertEquals(1, values.DocValueCount());
                    AssertEquals(docValues[doc], values.NextValue());
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, values.NextDoc());

                // random forward jumps
                values = valuesSupplier(leaf);
                for (int doc = Random().NextInt(50); doc < maxDoc; doc += 1 + Random().NextInt(100))
                {
                    AssertTrue(values.AdvanceExact(doc));
                    AssertEquals(docValues[doc], values.NextValue());
                }

                // bulk retrieval
                NumericDocValues singleton = DocValues.UnwrapSingleton(valuesSupplier(leaf));
                AssertNotNull(singleton);
                int[] docs = new int[maxDoc];
                bool contiguous = Random().NextBoolean();
                int size = 0;
                for (int doc = 0; doc < maxDoc; doc++)
                {
                    if (contiguous || Random().NextBoolean())
                    {
                        docs[size++] = doc;
                    }
                }

                long[] bulk = new long[size];
                singleton.LongValues(size, docs, bulk, -1);
                for (int i = 0; i < size; i++)
                {
                    AssertEquals(docValues[docs[i]], bulk[i]);
                }

                // range evaluation
                singleton = DocValues.UnwrapSingleton(valuesSupplier(leaf));
                long min = Random().NextInt(numValues);
                long max = min + Random().NextInt(numValues);
                int from = Random().NextInt(maxDoc);
                int to = from + Random().NextInt(maxDoc - from + 1);
                FixedBitSet bitSet = new FixedBitSet(maxDoc);
                singleton.RangeIntoBitSet(from, to, min, max, bitSet, 0);
                for (int doc = 0; doc < maxDoc; doc++)
                {
                    long v = docValues[doc];
                    AssertEquals("doc=" + doc, doc >= from && doc < to && v >= min && v <= max, bitSet.Get(doc));
                }
            }
        }
    }

    public virtual void TestValuesNotFromSkipperWhenIntervalHoldsMultipleValues()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        using (Lucene.Store.Directory directory = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("dv", i));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                NumericDocValues values = GetOnlyLeafReader(reader).GetNumericDocValues("dv");
                AssertNotEquals("SkipperNumericDocValues", values.GetType().GetSimpleName());
                for (int i = 0; i < numDocs; i++)
                {
                    AssertEquals(i, values.NextDoc());
                    AssertEquals(i, values.LongValue());
                }
            }
        }
    }

    // break on empty doc values
    public virtual void TestSkipperAllEqualValueWithGaps()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG, false)));
        using (Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int gaps = Random().NextInt(2, 10);
            int[] numDocs = new int[gaps];
            long totaldocs = 0;
            for (int i = 0; i < gaps; i++)
            {
                numDocs[i] = Random().NextInt(10) + 16;
                for (int j = 0; j < numDocs[i]; j++)
                {
                    Lucene.Document.Document subdoc = new Lucene.Document.Document();
                    subdoc.Add(new NumericDocValuesField("sort", totaldocs++));
                    subdoc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(subdoc);
                }

                // add doc with empty "dv"
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("sort", totaldocs++));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(DummyArrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                for (int i = 0; i < gaps; i++)
                {
                    AssertEquals(0L, skipper.MinValue(0));
                    AssertEquals(0L, skipper.MaxValue(0));
                    AssertEquals(numDocs[i], skipper.DocCount(0));
                    skipper.Advance(skipper.MaxDocID(0) + 1);
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    // break on multi-values
    public virtual void TestSkipperAllEqualValueWithMultiValues()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG, false)));
        using (Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int gaps = Random().NextInt(2, 10);
            int[] numDocs = new int[gaps];
            long totaldocs = 0;
            for (int i = 0; i < gaps; i++)
            {
                int docs = Random().NextInt(10) + 16;
                numDocs[i] += docs;
                for (int j = 0; j < docs; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", totaldocs++));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(doc);
                }

                if (i != gaps - 1)
                {
                    // add doc with mutivalues
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", totaldocs++));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(doc);
                    numDocs[i + 1] = 1;
                }
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(DummyArrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                for (int i = 0; i < gaps; i++)
                {
                    AssertEquals(0L, skipper.MinValue(0));
                    AssertEquals(0L, skipper.MaxValue(0));
                    AssertEquals(numDocs[i], skipper.DocCount(0));
                    skipper.Advance(skipper.MaxDocID(0) + 1);
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }
}