using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Standard;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90DocValuesFormat : BaseCompressingDocValuesFormatTestCase
{
    private readonly Codec codec = TestUtil.GetDefaultCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestSortedSetVariableLengthBigVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int numDocs = TEST_NIGHTLY ? AtLeast(100) : AtLeast(10);
            DoTestSortedSetVsStoredFields(numDocs, 1, 32766, 16, 100);
        }
    }

    public virtual void TestSortedSetVariableLengthManyVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(TestUtil.NextInt(Random(), 1024, 2049), 1, 500, 16, 100);
        }
    }

    public virtual void TestSortedVariableLengthBigVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedVsStoredFields(AtLeast(100), 1D, 1, 32766);
        }
    }

    public virtual void TestSortedVariableLengthManyVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedVsStoredFields(TestUtil.NextInt(Random(), 1024, 2049), 1D, 1, 500);
        }
    }

    public virtual void TestTermsEnumFixedWidth()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestTermsEnumRandom(TestUtil.NextInt(Random(), 1025, 5121), (() => TestUtil.RandomSimpleString(Random(), 10, 10)));
        }
    }

    public virtual void TestTermsEnumVariableWidth()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestTermsEnumRandom(TestUtil.NextInt(Random(), 1025, 5121), (() => TestUtil.RandomSimpleString(Random(), 1, 500)));
        }
    }

    public virtual void TestTermsEnumRandomMany()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestTermsEnumRandom(TestUtil.NextInt(Random(), 1025, 8121), (() => TestUtil.RandomSimpleString(Random(), 1, 500)));
        }
    }

    public virtual void TestTermsEnumLongSharedPrefixes()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestTermsEnumRandom(TestUtil.NextInt(Random(), 1025, 5121), (() =>
            {
                char[] chars = new char[Random().NextInt(500)];
                DummyArrays.Fill(chars, 'a');
                if (chars.Length > 0)
                {
                    chars[Random().NextInt(chars.Length)] = 'b';
                }

                return new string (chars);
            }));
        }
    }

    public virtual void TestSparseDocValuesVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSparseDocValuesVsStoredFields();
        }
    }

    private void DoTestSparseDocValuesVsStoredFields()
    {
        long[] values = new long[TestUtil.NextInt(Random(), 1, 500)];
        for (int i = 0; i < values.Length; ++i)
        {
            values[i] = Random().NextLong();
        }

        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        // sparse compression is only enabled if less than 1% of docs have a value
        int avgGap = 100;
        int numDocs = AtLeast(200);
        for (int i = Random().NextInt(avgGap * 2); i >= 0; --i)
        {
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        int maxNumValuesPerDoc = Random().NextBoolean() ? 1 : TestUtil.NextInt(Random(), 2, 5);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // single-valued
            long docValue = values[Random().NextInt(values.Length)];
            doc.Add(new NumericDocValuesField("numeric", docValue));
            doc.Add(new SortedDocValuesField("sorted", new BytesRef(Convert.ToString(docValue))));
            doc.Add(new BinaryDocValuesField("binary", new BytesRef(Convert.ToString(docValue))));
            doc.Add(new StoredField("value", docValue));
            // multi-valued
            int numValues = TestUtil.NextInt(Random(), 1, maxNumValuesPerDoc);
            for (int j = 0; j < numValues; ++j)
            {
                docValue = values[Random().NextInt(values.Length)];
                doc.Add(new SortedNumericDocValuesField("sorted_numeric", docValue));
                doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef(Convert.ToString(docValue))));
                doc.Add(new StoredField("values", docValue));
            }

            writer.AddDocument(doc);
            // add a gap
            for (int j = TestUtil.NextInt(Random(), 0, avgGap * 2); j >= 0; --j)
            {
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            }
        }

        if (Random().NextBoolean())
        {
            writer.ForceMerge(1);
        }

        IndexReader indexReader = writer.GetReader();
        writer.Dispose();
        foreach (LeafReaderContext context in indexReader.Leaves())
        {
            LeafReader reader = context.Reader();
            NumericDocValues numeric = DocValues.GetNumeric(reader, "numeric");
            SortedDocValues sorted = DocValues.GetSorted(reader, "sorted");
            BinaryDocValues binary = DocValues.GetBinary(reader, "binary");
            SortedNumericDocValues sortedNumeric = DocValues.GetSortedNumeric(reader, "sorted_numeric");
            SortedSetDocValues sortedSet = DocValues.GetSortedSet(reader, "sorted_set");
            StoredFields storedFields = reader.StoredFields();
            for (int i = 0; i < reader.MaxDoc(); ++i)
            {
                Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
                IndexableField valueField = doc.GetField("value");
                long value = valueField == null ? null : valueField.NumericValue().LongValue();
                if (value == null)
                {
                    AssertTrue(numeric.DocID() + " vs " + i, numeric.DocID() < i);
                }
                else
                {
                    AssertEquals(i, numeric.NextDoc());
                    AssertEquals(i, binary.NextDoc());
                    AssertEquals(i, sorted.NextDoc());
                    AssertEquals(value.LongValue(), numeric.LongValue());
                    AssertTrue(sorted.OrdValue() >= 0);
                    AssertEquals(new BytesRef(Convert.ToString(value)), sorted.LookupOrd(sorted.OrdValue()));
                    AssertEquals(new BytesRef(Convert.ToString(value)), binary.BinaryValue());
                }

                IndexableField[] valuesFields = doc.GetFields("values");
                if (valuesFields.Length == 0)
                {
                    AssertTrue(sortedNumeric.DocID() + " vs " + i, sortedNumeric.DocID() < i);
                }
                else
                {
                    HashSet<long> valueSet = new HashSet();
                    foreach (IndexableField sf in valuesFields)
                    {
                        valueSet.Add(sf.NumericValue().LongValue());
                    }

                    AssertEquals(i, sortedNumeric.NextDoc());
                    AssertEquals(valuesFields.Length, sortedNumeric.DocValueCount());
                    for (int j = 0; j < sortedNumeric.DocValueCount(); ++j)
                    {
                        AssertTrue(valueSet.Contains(sortedNumeric.NextValue()));
                    }

                    AssertEquals(i, sortedSet.NextDoc());
                    AssertEquals(valueSet.Count, sortedSet.DocValueCount());
                    for (int j = 0; j < sortedSet.DocValueCount(); ++j)
                    {
                        long ord = sortedSet.NextOrd();
                        AssertTrue(valueSet.Contains(long.Parse(sortedSet.LookupOrd(ord).Utf8ToString())));
                    }
                }
            }
        }

        indexReader.Dispose();
        dir.Dispose();
    }

    // TODO: try to refactor this and some termsenum tests into the base class.
    // to do this we need to fix the test class to get a DVF not a Codec so we can setup
    // the postings format correctly.
    private void DoTestTermsEnumRandom(int numDocs, Func<string> valuesProducer)
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergeScheduler(new SerialMergeScheduler());
        // set to duel against a codec which has ordinals:
        PostingsFormat pf = TestUtil.GetPostingsFormatWithOrds(Random());
        DocValuesFormat dv = ((PerFieldDocValuesFormat)(GetCodec().DocValuesFormat())).GetDocValuesFormatForField("random_field_name");
        conf.SetCodec(new AnonymousAssertingCodec());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        // index some docs
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field idField = new StringField("id", Convert.ToString(i), Field.Store.NO);
            doc.Add(idField);
            int numValues = Random().NextInt(17);
            // create a random list of strings
            IList<string> values = new List();
            for (int v = 0; v < numValues; v++)
            {
                values.Add(valuesProducer.Get());
            }

            // add in any order to the indexed field
            List<string> unordered = new List(values);
            Collections.Shuffle(unordered, Random());
            foreach (string v in values)
            {
                doc.Add(NewStringField("indexed", v, Field.Store.NO));
            }

            // add in any order to the dv field
            List<string> unordered2 = new List(values);
            Collections.Shuffle(unordered2, Random());
            foreach (string v in unordered2)
            {
                doc.Add(new SortedSetDocValuesField("dv", new BytesRef(v)));
            }

            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        // compare per-segment
        Org.Apache.Lucene.Index.DirectoryReader ir = writer.GetReader();
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            Terms terms = r.Terms("indexed");
            if (terms != null)
            {
                SortedSetDocValues ssdv = r.GetSortedSetDocValues("dv");
                AssertEquals(terms.Count, ssdv.GetValueCount());
                Org.Apache.Lucene.Index.TermsEnum expected = terms.GetEnumerator();
                Org.Apache.Lucene.Index.TermsEnum actual = r.GetSortedSetDocValues("dv").TermsEnum();
                AssertEquals(terms.Count, expected, actual);
                DoTestSortedSetEnumAdvanceIndependently(ssdv);
            }
        }

        ir.Dispose();
        writer.ForceMerge(1);
        // now compare again after the merge
        ir = writer.GetReader();
        LeafReader ar = GetOnlyLeafReader(ir);
        Terms terms = ar.Terms("indexed");
        if (terms != null)
        {
            AssertEquals(terms.Count, ar.GetSortedSetDocValues("dv").GetValueCount());
            Org.Apache.Lucene.Index.TermsEnum expected = terms.GetEnumerator();
            Org.Apache.Lucene.Index.TermsEnum actual = ar.GetSortedSetDocValues("dv").TermsEnum();
            AssertEquals(terms.Count, expected, actual);
        }

        ir.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return pf;
        }

        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return dv;
        }
    }

    private void AssertEquals(long numOrds, Org.Apache.Lucene.Index.TermsEnum expected, Org.Apache.Lucene.Index.TermsEnum actual)
    {
        BytesRef @ref;
        // sequential next() through all terms
        while ((@ref = expected.Next()) != null)
        {
            AssertEquals(@ref, actual.Next());
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        AssertNull(actual.Next());
        // sequential seekExact(ord) through all terms
        for (long i = 0; i < numOrds; i++)
        {
            expected.SeekExact(i);
            actual.SeekExact(i);
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        // sequential seekExact(BytesRef) through all terms
        for (long i = 0; i < numOrds; i++)
        {
            expected.SeekExact(i);
            AssertTrue(actual.SeekExact(expected.Term()));
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        // sequential seekCeil(BytesRef) through all terms
        for (long i = 0; i < numOrds; i++)
        {
            expected.SeekExact(i);
            AssertEquals(SeekStatus.FOUND, actual.SeekCeil(expected.Term()));
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        // random seekExact(ord)
        for (long i = 0; i < numOrds; i++)
        {
            long randomOrd = TestUtil.NextLong(Random(), 0, numOrds - 1);
            expected.SeekExact(randomOrd);
            actual.SeekExact(randomOrd);
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        // random seekExact(BytesRef)
        for (long i = 0; i < numOrds; i++)
        {
            long randomOrd = TestUtil.NextLong(Random(), 0, numOrds - 1);
            expected.SeekExact(randomOrd);
            actual.SeekExact(expected.Term());
            AssertEquals(expected.Ord(), actual.Ord());
            AssertEquals(expected.Term(), actual.Term());
        }

        // random seekCeil(BytesRef)
        for (long i = 0; i < numOrds; i++)
        {
            BytesRef target = new BytesRef(TestUtil.RandomUnicodeString(Random()));
            Org.Apache.Lucene.Index.TermsEnum.SeekStatus expectedStatus = expected.SeekCeil(target);
            AssertEquals(expectedStatus, actual.SeekCeil(target));
            if (expectedStatus != SeekStatus.END)
            {
                AssertEquals(expected.Ord(), actual.Ord());
                AssertEquals(expected.Term(), actual.Term());
            }
        }
    }

    public virtual void TestSortedSetAroundBlockSize()
    {
        int frontier = 1 << Lucene90DocValuesFormat.DIRECT_MONOTONIC_BLOCK_SHIFT;
        for (int maxDoc = frontier - 1; maxDoc <= frontier + 1; ++maxDoc)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
            ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            SortedSetDocValuesField field1 = new SortedSetDocValuesField("sset", new BytesRef());
            doc.Add(field1);
            SortedSetDocValuesField field2 = new SortedSetDocValuesField("sset", new BytesRef());
            doc.Add(field2);
            for (int i = 0; i < maxDoc; ++i)
            {
                BytesRef s1 = new BytesRef(TestUtil.RandomSimpleString(Random(), 2));
                BytesRef s2 = new BytesRef(TestUtil.RandomSimpleString(Random(), 2));
                field1.SetBytesValue(s1);
                field2.SetBytesValue(s2);
                w.AddDocument(doc);
                HashSet<BytesRef> set = new TreeSet(Arrays.AsList(s1, s2));
                @out.WriteVInt(set.Count);
                foreach (BytesRef @ref in set)
                {
                    @out.WriteVInt(@ref.length);
                    @out.WriteBytes(@ref.bytes, @ref.offset, @ref.length);
                }
            }

            w.ForceMerge(1);
            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            w.Dispose();
            LeafReader sr = GetOnlyLeafReader(r);
            AssertEquals(maxDoc, sr.MaxDoc());
            SortedSetDocValues values = sr.GetSortedSetDocValues("sset");
            AssertNotNull(values);
            ByteBuffersDataInput @in = @out.ToDataInput();
            BytesRefBuilder b = new BytesRefBuilder();
            for (int i = 0; i < maxDoc; ++i)
            {
                AssertEquals(i, values.NextDoc());
                int numValues = @in.ReadVInt();
                AssertEquals(numValues, values.DocValueCount());
                for (int j = 0; j < numValues; ++j)
                {
                    b.SetLength(@in.ReadVInt());
                    b.Grow(b.Length());
                    @in.ReadBytes(b.Bytes(), 0, b.Length());
                    AssertEquals(b.Get(), values.LookupOrd(values.NextOrd()));
                }
            }

            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSortedNumericAroundBlockSize()
    {
        int frontier = 1 << Lucene90DocValuesFormat.DIRECT_MONOTONIC_BLOCK_SHIFT;
        for (int maxDoc = frontier - 1; maxDoc <= frontier + 1; ++maxDoc)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
            ByteBuffersDataOutput buffer = new ByteBuffersDataOutput();
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("snum", 0L);
            doc.Add(field1);
            SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("snum", 0L);
            doc.Add(field2);
            for (int i = 0; i < maxDoc; ++i)
            {
                long s1 = Random().NextInt(100);
                long s2 = Random().NextInt(100);
                field1.SetLongValue(s1);
                field2.SetLongValue(s2);
                w.AddDocument(doc);
                buffer.WriteVLong(Math.Min(s1, s2));
                buffer.WriteVLong(Math.Max(s1, s2));
            }

            w.ForceMerge(1);
            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            w.Dispose();
            LeafReader sr = GetOnlyLeafReader(r);
            AssertEquals(maxDoc, sr.MaxDoc());
            SortedNumericDocValues values = sr.GetSortedNumericDocValues("snum");
            AssertNotNull(values);
            ByteBuffersDataInput dataInput = buffer.ToDataInput();
            for (int i = 0; i < maxDoc; ++i)
            {
                AssertEquals(i, values.NextDoc());
                AssertEquals(2, values.DocValueCount());
                AssertEquals(dataInput.ReadVLong(), values.NextValue());
                AssertEquals(dataInput.ReadVLong(), values.NextValue());
            }

            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSortedNumericBlocksOfVariousBitsPerValue()
    {
        DoTestSortedNumericBlocksOfVariousBitsPerValue((() => TestUtil.NextInt(Random(), 1, 3)));
    }

    public virtual void TestSparseSortedNumericBlocksOfVariousBitsPerValue()
    {
        DoTestSortedNumericBlocksOfVariousBitsPerValue((() => TestUtil.NextInt(Random(), 0, 2)));
    }

    public virtual void TestNumericBlocksOfVariousBitsPerValue()
    {
        DoTestSparseNumericBlocksOfVariousBitsPerValue(1);
    }

    public virtual void TestSparseNumericBlocksOfVariousBitsPerValue()
    {
        DoTestSparseNumericBlocksOfVariousBitsPerValue(Random().NextDouble());
    }

    // The LUCENE-8585 jump-tables enables O(1) skipping of IndexedDISI blocks, DENSE block lookup
    // and numeric multi blocks. This test focuses on testing these jumps.
    public virtual void TestNumericFieldJumpTables()
    {
        // IndexedDISI block skipping only activated if target >= current+2, so we need at least 5
        // blocks to
        // trigger consecutive block skips
        int maxDoc = AtLeast(5 * 65536);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = CreateFastIndexWriter(dir, maxDoc);
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field storedField = NewStringField("stored", "", Field.Store.YES);
        Org.Apache.Lucene.Document.Field dvField = new NumericDocValuesField("dv", 0);
        for (int i = 0; i < maxDoc; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            idField.SetStringValue(Integer.ToBinaryString(i));
            doc.Add(idField);
            if (Random().NextInt(100) > 10)
            {
                // Skip 10% to make DENSE blocks
                int value = Random().NextInt(100000);
                storedField.SetStringValue(Convert.ToString(value));
                doc.Add(storedField);
                dvField.SetLongValue(value);
                doc.Add(dvField);
            }

            iw.AddDocument(doc);
        }

        iw.Flush();
        // Single segment to force large enough structures
        iw.ForceMerge(1, true);
        iw.Commit();
        iw.Dispose();
        AssertDVIterate(dir);
        AssertDVAdvance(dir, Rarely() ? 1 : 7); // 1 is heavy (~20 s), so we do it rarely. 7 is a lot faster (8 s)
        dir.Dispose();
    }

    private Org.Apache.Lucene.Index.IndexWriter CreateFastIndexWriter(Org.Apache.Lucene.Store.Directory dir, int maxBufferedDocs)
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxBufferedDocs(maxBufferedDocs);
        conf.SetRAMBufferSizeMB(-1);
        conf.SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        return new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
    }

    private static LongSupplier BlocksOfVariousBPV()
    {
        // this helps exercise GCD compression:
        long mul = TestUtil.NextInt(Random(), 1, 100);
        long min = Random().NextInt();
        return new AnonymousLongSupplier(min, mul);
    }

    private sealed class AnonymousLongSupplier : LongSupplier
    {
        internal int i = Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE;
        internal int maxDelta;
        public long GetAsLong()
        {
            if (i == Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE)
            {
                // change the range of the random generated values on block boundaries, so we exercise
                // different bits-per-value for each block, and encourage block compression
                maxDelta = 1 << Random().NextInt(5);
                i = 0;
            }

            i++;
            return min + mul * Random().NextInt(maxDelta);
        }

        private readonly long min;
        private readonly // this helps exercise GCD compression:
        long mul;
        public AnonymousLongSupplier(long min, // this helps exercise GCD compression:
        long mul)
        {
            this.min = min;
            this.mul = mul;
        }
    }

    private void DoTestSortedNumericBlocksOfVariousBitsPerValue(LongSupplier counts)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxBufferedDocs(AtLeast(Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE));
        conf.SetRAMBufferSizeMB(-1);
        conf.SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE * 3);
        LongSupplier values = BlocksOfVariousBPV();
        IList<long[]> writeDocValues = new List();
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int valueCount = (int)(counts.GetAsLong());
            long[] valueArray = new long[valueCount];
            for (int j = 0; j < valueCount; j++)
            {
                long value = values.GetAsLong();
                valueArray[j] = value;
                doc.Add(new SortedNumericDocValuesField("dv", value));
            }

            DummyArrays.Sort(valueArray);
            writeDocValues.Add(valueArray);
            for (int j = 0; j < valueCount; j++)
            {
                doc.Add(new StoredField("stored", Convert.ToString(valueArray[j])));
            }

            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        writer.ForceMerge(1);
        writer.Dispose();
        // compare
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(r, "dv");
            StoredFields storedFields = r.StoredFields();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                if (i > docValues.DocID())
                {
                    docValues.NextDoc();
                }

                string[] expectedStored = storedFields.Document(i).GetValues("stored");
                if (i < docValues.DocID())
                {
                    AssertEquals(0, expectedStored.Length);
                }
                else
                {
                    long[] readValueArray = new long[docValues.DocValueCount()];
                    string[] actualDocValue = new string[docValues.DocValueCount()];
                    for (int j = 0; j < docValues.DocValueCount(); ++j)
                    {
                        long actualDV = docValues.NextValue();
                        readValueArray[j] = actualDV;
                        actualDocValue[j] = Convert.ToString(readValueArray[j]);
                    }

                    long[] writeValueArray = writeDocValues[i];
                    // compare write values and read values
                    AssertArrayEquals(readValueArray, writeValueArray);
                    // compare dv and stored values
                    AssertArrayEquals(expectedStored, actualDocValue);
                }
            }
        }

        ir.Dispose();
        dir.Dispose();
    }

    private void DoTestSparseNumericBlocksOfVariousBitsPerValue(double density)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxBufferedDocs(AtLeast(Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE));
        conf.SetRAMBufferSizeMB(-1);
        conf.SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field storedField = NewStringField("stored", "", Field.Store.YES);
        Org.Apache.Lucene.Document.Field dvField = new NumericDocValuesField("dv", 0);
        doc.Add(storedField);
        doc.Add(dvField);
        int numDocs = AtLeast(Lucene90DocValuesFormat.NUMERIC_BLOCK_SIZE * 3);
        LongSupplier longs = BlocksOfVariousBPV();
        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextDouble() > density)
            {
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                continue;
            }

            long value = longs.GetAsLong();
            storedField.SetStringValue(Convert.ToString(value));
            dvField.SetLongValue(value);
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        // compare
        AssertDVIterate(dir);
        AssertDVAdvance(dir, 1); // Tests all jump-lengths from 1 to maxDoc (quite slow ~= 1 minute for 200K docs)
        dir.Dispose();
    }

    // Tests that advanceExact does not change the outcome
    private void AssertDVAdvance(Org.Apache.Lucene.Store.Directory dir, int jumpStep)
    {
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            StoredFields storedFields = r.StoredFields();
            for (int jump = jumpStep; jump < r.MaxDoc(); jump += jumpStep)
            {
                // Create a new instance each time to ensure jumps from the beginning
                NumericDocValues docValues = DocValues.GetNumeric(r, "dv");
                for (int docID = 0; docID < r.MaxDoc(); docID += jump)
                {
                    string @base = "document #" + docID + "/" + r.MaxDoc() + ", jumping " + jump + " from #" + (docID - jump);
                    string storedValue = storedFields.Document(docID)["stored"];
                    if (storedValue == null)
                    {
                        AssertFalse("There should be no DocValue for " + @base, docValues.AdvanceExact(docID));
                    }
                    else
                    {
                        AssertTrue("There should be a DocValue for " + @base, docValues.AdvanceExact(docID));
                        AssertEquals("The doc value should be correct for " + @base, long.Parse(storedValue), docValues.LongValue());
                    }
                }
            }
        }

        ir.Dispose();
    }

    public virtual void TestReseekAfterSkipDecompression()
    {
        int CARDINALITY = (Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SIZE << 1) + 11;
        HashSet<string> valueSet = CollectionUtil.NewHashSet(CARDINALITY);
        for (int i = 0; i < CARDINALITY; i++)
        {
            valueSet.Add(TestUtil.RandomSimpleString(Random(), 64));
        }

        IList<string> values = new List(valueSet);
        Collections.Sort(values);
        // Create one non-existent value just between block-1 and block-2.
        string nonexistentValue = values[Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SIZE - 1] + TestUtil.RandomSimpleString(Random(), 64, 128);
        int docValues = values.Count;
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            Analyzer analyzer = new StandardAnalyzer();
            Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer);
            config.SetCodec(GetCodec());
            config.SetUseCompoundFile(false);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, config);
            for (int i = 0; i < 280; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "Doc" + i, Field.Store.NO));
                doc.Add(new SortedDocValuesField("sdv", new BytesRef(values[i % docValues])));
                writer.AddDocument(doc);
            }

            writer.Commit();
            writer.ForceMerge(1);
            Org.Apache.Lucene.Index.DirectoryReader dReader = DirectoryReader.Open(writer);
            writer.Dispose();
            LeafReader reader = GetOnlyLeafReader(dReader);
            // Check values count.
            SortedDocValues ssdvMulti = reader.GetSortedDocValues("sdv");
            AssertEquals(docValues, ssdvMulti.GetValueCount());
            // Seek to first block.
            int ord1 = ssdvMulti.LookupTerm(new BytesRef(values[0]));
            AssertTrue(ord1 >= 0);
            int ord2 = ssdvMulti.LookupTerm(new BytesRef(values[1]));
            AssertTrue(ord2 >= ord1);
            // Ensure re-seek logic is correct after skip-decompression.
            int nonexistentOrd2 = ssdvMulti.LookupTerm(new BytesRef(nonexistentValue));
            AssertTrue(nonexistentOrd2 < 0);
            dReader.Dispose();
        }
    }

    public virtual void TestLargeTermsCompression()
    {
        int CARDINALITY = 64;
        HashSet<string> valuesSet = new HashSet();
        for (int i = 0; i < CARDINALITY; ++i)
        {
            int length = TestUtil.NextInt(Random(), 512, 1024);
            valuesSet.Add(TestUtil.RandomSimpleString(Random(), length));
        }

        int valuesCount = valuesSet.Count;
        IList<string> values = new List(valuesSet);
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            Analyzer analyzer = new StandardAnalyzer();
            Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer);
            config.SetCodec(GetCodec());
            config.SetUseCompoundFile(false);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, config);
            for (int i = 0; i < 256; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "Doc" + i, Field.Store.NO));
                doc.Add(new SortedDocValuesField("sdv", new BytesRef(values[i % valuesCount])));
                writer.AddDocument(doc);
            }

            writer.Commit();
            writer.ForceMerge(1);
            Org.Apache.Lucene.Index.DirectoryReader ireader = DirectoryReader.Open(writer);
            writer.Dispose();
            LeafReader reader = GetOnlyLeafReader(ireader);
            // Check values count.
            SortedDocValues ssdvMulti = reader.GetSortedDocValues("sdv");
            AssertEquals(valuesCount, ssdvMulti.GetValueCount());
            ireader.Dispose();
        }
    }

    public virtual void TestSortedTermsDictLookupOrd()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        SortedDocValuesField field = new SortedDocValuesField("foo", new BytesRef());
        doc.Add(field);
        int numDocs = AtLeast(Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SIZE + 1);
        for (int i = 0; i < numDocs; ++i)
        {
            field.SetBytesValue(new BytesRef("" + i));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        LeafReader leafReader = GetOnlyLeafReader(reader);
        DoTestTermsDictLookupOrd(leafReader.GetSortedDocValues("foo").TermsEnum());
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedSetTermsDictLookupOrd()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        SortedSetDocValuesField field = new SortedSetDocValuesField("foo", new BytesRef());
        doc.Add(field);
        int numDocs = AtLeast(2 * Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SIZE + 1);
        for (int i = 0; i < numDocs; ++i)
        {
            field.SetBytesValue(new BytesRef("" + i));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        LeafReader leafReader = GetOnlyLeafReader(reader);
        DoTestTermsDictLookupOrd(leafReader.GetSortedSetDocValues("foo").TermsEnum());
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private void DoTestTermsDictLookupOrd(Org.Apache.Lucene.Index.TermsEnum te)
    {
        IList<BytesRef> terms = new List();
        for (BytesRef term = te.Next(); term != null; term = te.Next())
        {
            terms.Add(BytesRef.DeepCopyOf(term));
        }

        // iterate in order
        for (int i = 0; i < terms.Count; ++i)
        {
            te.SeekExact(i);
            AssertEquals(terms[i], te.Term());
        }

        // iterate in reverse order
        for (int i = terms.Count - 1; i >= 0; --i)
        {
            te.SeekExact(i);
            AssertEquals(terms[i], te.Term());
        }

        // iterate in forward order with random gaps
        for (int i = Random().NextInt(5); i < terms.Count; i += Random().NextInt(5))
        {
            te.SeekExact(i);
            AssertEquals(terms[i], te.Term());
        }
    }

    // Exercise the logic that leverages the first term of a block as a dictionary for suffixes of
    // other terms
    public virtual void TestTermsEnumDictionary()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        SortedDocValuesField field = new SortedDocValuesField("field", new BytesRef("abc0defghijkl"));
        doc.Add(field);
        iwriter.AddDocument(doc);
        field.SetBytesValue(new BytesRef("abc1defghijkl"));
        iwriter.AddDocument(doc);
        field.SetBytesValue(new BytesRef("abc2defghijkl"));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        LeafReader leafReader = GetOnlyLeafReader(reader);
        SortedDocValues values = leafReader.GetSortedDocValues("field");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = values.TermsEnum();
        AssertEquals(new BytesRef("abc0defghijkl"), termsEnum.Next());
        AssertEquals(new BytesRef("abc1defghijkl"), termsEnum.Next());
        AssertEquals(new BytesRef("abc2defghijkl"), termsEnum.Next());
        AssertNull(termsEnum.Next());
        reader.Dispose();
        directory.Dispose();
    }

    // Testing termsEnum seekCeil edge case, where inconsistent internal state led to
    // IndexOutOfBoundsException
    // see https://github.com/apache/lucene/pull/12555 for details
    public virtual void TestTermsEnumConsistency()
    {
        int numTerms = Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SIZE + 10; // need more than one block of unique terms.
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // for simplicity, we will generate sorted list of terms which are a) unique b) all greater than
        // the term that we want to use for the test
        char termA = 'A';
        Func<int, string> stringSupplier = ((int n) =>
        {
            if (!(n < 25 * 25))
                Debug.Fail("n<25*25");
            char[] chars = new char[]
            {
                (char)((termA + 1 + n / 25)),
                (char)((termA + 1 + n % 25))
            };
            return new string (chars);
        });
        SortedDocValuesField field = new SortedDocValuesField("field", new BytesRef(stringSupplier.Apply(0)));
        doc.Add(field);
        iwriter.AddDocument(doc);
        for (int i = 1; i < numTerms; i++)
        {
            field.SetBytesValue(new BytesRef(stringSupplier.Apply(i)));
            iwriter.AddDocument(doc);
        }

        // merging to one segment to make sure we have more than one block (TERMS_DICT_BLOCK_LZ4_SIZE)
        // in a segment, to trigger next block decompression.
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        LeafReader leafReader = GetOnlyLeafReader(reader);
        SortedDocValues values = leafReader.GetSortedDocValues("field");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = values.TermsEnum();
        // Position terms enum at 0
        termsEnum.SeekExact(0L);
        AssertEquals(0, termsEnum.Ord());
        // seekCeil to a term which doesn't exist in the index
        AssertEquals(SeekStatus.NOT_FOUND, termsEnum.SeekCeil(new BytesRef("A")));
        // ... and before any other term in the index
        AssertEquals(0, termsEnum.Ord());
        AssertEquals(new BytesRef(stringSupplier.Apply(0)), termsEnum.Term());
        // read more than one block of terms to trigger next block decompression
        for (int i = 1; i < numTerms; i++)
        {
            AssertEquals(new BytesRef(stringSupplier.Apply(i)), termsEnum.Next());
        }

        AssertNull(termsEnum.Next());
        reader.Dispose();
        directory.Dispose();
    }
}