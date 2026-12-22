using static Lucene.Search.DocIdSetIterator;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Tests.Index;
public abstract class BaseNormsFormatTestCase : BaseIndexFileFormatTestCase
{
    /// <summary>
    /// Whether the codec supports sparse values.
    /// </summary>
    protected virtual bool CodecSupportsSparsity()
    {
        return true;
    }

    public virtual void TestByteRange()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }
    }

    public virtual void TestSparseByteRange()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier1(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier1/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier1(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }
    }

    public virtual void TestShortRange()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier2(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier2/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier2(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, short.MinValue, short.MaxValue);
        }
    }

    public virtual void TestSparseShortRange()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier3(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier3/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier3(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, short.MinValue, short.MaxValue);
        }
    }

    public virtual void TestLongRange()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier4(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier4/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier4(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, long.MinValue, long.MaxValue);
        }
    }

    public virtual void TestSparseLongRange()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier5(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier5/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier5(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return TestUtil.NextLong(r, long.MinValue, long.MaxValue);
        }
    }

    public virtual void TestFullLongRange()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier6(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier6/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier6(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            int thingToDo = r.NextInt(3);
            switch (thingToDo)
            {
                case 0:
                    return long.MinValue;
                case 1:
                    return long.MaxValue;
                default:
                    return TestUtil.NextLong(r, long.MinValue, long.MaxValue);
                    break;
            }
        }
    }

    public virtual void TestSparseFullLongRange()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier7(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier7/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier7(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            int thingToDo = r.NextInt(3);
            switch (thingToDo)
            {
                case 0:
                    return long.MinValue;
                case 1:
                    return long.MaxValue;
                default:
                    return TestUtil.NextLong(r, long.MinValue, long.MaxValue);
                    break;
            }
        }
    }

    public virtual void TestFewValues()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier8(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier8/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier8(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextBoolean() ? 20 : 3;
        }
    }

    public virtual void TestFewSparseValues()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier9(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier9/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier9(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextBoolean() ? 20 : 3;
        }
    }

    public virtual void TestFewLargeValues()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier10(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier10/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier10(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextBoolean() ? 1000000L : -5000;
        }
    }

    public virtual void TestFewSparseLargeValues()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier11(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier11/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier11(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextBoolean() ? 1000000L : -5000;
        }
    }

    public virtual void TestAllZeros()
    {
        int iterations = AtLeast(1);
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier12().GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier12/* : LongSupplier*/
    {
        public long GetAsLong()
        {
            return 0;
        }
    }

    public virtual void TestSparseAllZeros()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier13().GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier13/* : LongSupplier*/
    {
        public long GetAsLong()
        {
            return 0;
        }
    }

    public virtual void TestMostZeros()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier14(r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier14/* : LongSupplier*/
    {
        private Random r;

        public AnonymousLongSupplier14(Random r)
        {
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? TestUtil.NextLong(r, byte.MinValue, byte.MaxValue) : 0;
        }
    }

    public virtual void TestOutliers()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            long commonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier15(commonValue, r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier15/* : LongSupplier*/
    {
        private long commonValue;
        private readonly Random r;

        public AnonymousLongSupplier15(long commonValue, Random r)
        {
            this.commonValue = commonValue;
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? TestUtil.NextLong(r, byte.MinValue, byte.MaxValue) : commonValue;
        }
    }

    public virtual void TestSparseOutliers()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            long commonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier16(commonValue, r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier16/* : LongSupplier*/
    {
        private long commonValue;
        private readonly Random r;

        public AnonymousLongSupplier16(long commonValue, Random r)
        {
            this.commonValue = commonValue;
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? TestUtil.NextLong(r, byte.MinValue, byte.MaxValue) : commonValue;
        }
    }

    public virtual void TestOutliers2()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            long commonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            long uncommonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            DoTestNormsVersusDocValues(1, new AnonymousLongSupplier17(commonValue, uncommonValue,r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier17/* : LongSupplier*/
    {
        private long commonValue;
        private long uncommonValue;
        private readonly Random r;

        public AnonymousLongSupplier17(long commonValue, long uncommonValue, Random r)
        {
            this.commonValue = commonValue;
            this.uncommonValue = uncommonValue;
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? uncommonValue : commonValue;
        }
    }

    public virtual void TestSparseOutliers2()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; i++)
        {
            long commonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            long uncommonValue = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
            DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier18(commonValue, uncommonValue, r).GetAsLong);
        }
    }

    private sealed class AnonymousLongSupplier18/* : LongSupplier*/
    {
        private long commonValue;
        private long uncommonValue;
        private readonly Random r;

        public AnonymousLongSupplier18(long commonValue, long uncommonValue, Random r)
        {
            this.commonValue = commonValue;
            this.uncommonValue = uncommonValue;
            this.r = r;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? uncommonValue : commonValue;
        }
    }

    public virtual void TestNCommon()
    {
        Random r = Random();
        int N = TestUtil.NextInt(r, 2, 15);
        long[] commonValues = new long[N];
        for (int j = 0; j < N; ++j)
        {
            commonValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }

        int numOtherValues = TestUtil.NextInt(r, 2, 256 - N);
        long[] otherValues = new long[numOtherValues];
        for (int j = 0; j < numOtherValues; ++j)
        {
            otherValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }

        DoTestNormsVersusDocValues(1, new AnonymousLongSupplier19(commonValues, numOtherValues, otherValues,r, N).GetAsLong);
    }

    private sealed class AnonymousLongSupplier19/* : LongSupplier*/
    {
        private long[] commonValues;
        private int numOtherValues;
        private long[] otherValues;
        private readonly Random r;
        private readonly int N;

        public AnonymousLongSupplier19(long[] commonValues, int numOtherValues, long[] otherValues, Random r, int N)
        {
            this.commonValues = commonValues;
            this.numOtherValues = numOtherValues;
            this.otherValues = otherValues;
            this.r = r;
            this.N = N;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? otherValues[r.NextInt(numOtherValues - 1)] : commonValues[r.NextInt(N - 1)];
        }
    }

    public virtual void TestSparseNCommon()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        Random r = Random();
        int N = TestUtil.NextInt(r, 2, 15);
        long[] commonValues = new long[N];
        for (int j = 0; j < N; ++j)
        {
            commonValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }

        int numOtherValues = TestUtil.NextInt(r, 2, 256 - N);
        long[] otherValues = new long[numOtherValues];
        for (int j = 0; j < numOtherValues; ++j)
        {
            otherValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
        }

        DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier20(otherValues, commonValues, numOtherValues, r, N).GetAsLong);
    }

    private sealed class AnonymousLongSupplier20/* : LongSupplier*/
    {
        private long[] otherValues;
        private long[] commonValues;
        private int numOtherValues;
        private Random r;
        private int N;

        public AnonymousLongSupplier20(long[] otherValues, long[] commonValues, int numOtherValues, Random r, int N)
        {
            this.otherValues = otherValues;
            this.commonValues = commonValues;
            this.numOtherValues = numOtherValues;
            this.r = r;
            this.N = N;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? otherValues[r.NextInt(numOtherValues - 1)] : commonValues[r.NextInt(N - 1)];
        }
    }

    /// <summary>
    /// a more thorough n-common that tests all low bpv
    /// </summary>
    [Nightly]
    public virtual void TestNCommonBig()
    {
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; ++i)
        {
            // 16 is 4 bpv, the max before we jump to 8bpv
            for (int n = 2; n < 16; ++n)
            {
                int N = n;
                long[] commonValues = new long[N];
                for (int j = 0; j < N; ++j)
                {
                    commonValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
                }

                int numOtherValues = TestUtil.NextInt(r, 2, 256 - N);
                long[] otherValues = new long[numOtherValues];
                for (int j = 0; j < numOtherValues; ++j)
                {
                    otherValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
                }

                DoTestNormsVersusDocValues(1, new AnonymousLongSupplier21(otherValues, numOtherValues, commonValues, r, N).GetAsLong);
            }
        }
    }

    private sealed class AnonymousLongSupplier21/* : LongSupplier*/
    {
        private long[] otherValues;
        private int numOtherValues;
        private long[] commonValues;
        private Random r;
        private int N;

        public AnonymousLongSupplier21(long[] otherValues, int numOtherValues, long[] commonValues, Random r, int N)
        {
            this.otherValues = otherValues;
            this.numOtherValues = numOtherValues;
            this.commonValues = commonValues;
            this.r = r;
            this.N = N;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? otherValues[r.NextInt(numOtherValues - 1)] : commonValues[r.NextInt(N - 1)];
        }
    }

    /// <summary>
    /// a more thorough n-common that tests all low bpv and sparse docs
    /// </summary>
    [Nightly]
    public virtual void TestSparseNCommonBig()
    {
        AssumeTrue("Requires sparse norms support", CodecSupportsSparsity());
        int iterations = AtLeast(1);
        Random r = Random();
        for (int i = 0; i < iterations; ++i)
        {
            // 16 is 4 bpv, the max before we jump to 8bpv
            for (int n = 2; n < 16; ++n)
            {
                int N = n;
                long[] commonValues = new long[N];
                for (int j = 0; j < N; ++j)
                {
                    commonValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
                }

                int numOtherValues = TestUtil.NextInt(r, 2, 256 - N);
                long[] otherValues = new long[numOtherValues];
                for (int j = 0; j < numOtherValues; ++j)
                {
                    otherValues[j] = TestUtil.NextLong(r, byte.MinValue, byte.MaxValue);
                }

                DoTestNormsVersusDocValues(Random().NextDouble(), new AnonymousLongSupplier22(otherValues, numOtherValues, commonValues, r, N).GetAsLong);
            }
        }
    }

    private sealed class AnonymousLongSupplier22/* : LongSupplier*/
    {
        private long[] otherValues;
        private int numOtherValues;
        private long[] commonValues;
        private Random r;
        private int N;

        public AnonymousLongSupplier22(long[] otherValues, int numOtherValues, long[] commonValues, Random r, int N)
        {
            this.otherValues = otherValues;
            this.numOtherValues = numOtherValues;
            this.commonValues = commonValues;
            this.r = r;
            this.N = N;
        }

        public long GetAsLong()
        {
            return r.NextInt(100) == 0 ? otherValues[r.NextInt(numOtherValues - 1)] : commonValues[r.NextInt(N - 1)];
        }
    }

    private void DoTestNormsVersusDocValues(double density, LongSupplier longs)
    {
        int numDocs = AtLeast(500);
        FixedBitSet docsWithField = new FixedBitSet(numDocs);
        int numDocsWithField = Math.Max(1, (int)((density * numDocs)));
        if (numDocsWithField == numDocs)
        {
            docsWithField.Set(0, numDocs);
        }
        else
        {
            int i = 0;
            while (i < numDocsWithField)
            {
                int subdoc = Random().NextInt(numDocs);
                if (docsWithField[subdoc] == false)
                {
                    docsWithField.Set(subdoc);
                    ++i;
                }
            }
        }

        long[] norms = new long[numDocsWithField];
        for (int i = 0; i < numDocsWithField; i++)
        {
            norms[i] = longs();
        }

        Lucene.Store.Directory dir = ApplyCreatedVersionMajor(NewDirectory());
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        CannedNormSimilarity sim = new CannedNormSimilarity(norms);
        conf.SetSimilarity(sim);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field indexedField = new TextField("indexed", "", Field.Store.NO);
        Lucene.Document.Field dvField = new NumericDocValuesField("dv", 0);
        doc.Add(idField);
        doc.Add(indexedField);
        doc.Add(dvField);
        for (int i = 0, j = 0; i < numDocs; i++)
        {
            idField.SetStringValue(Convert.ToString(i));
            if (docsWithField[i] == false)
            {
                Lucene.Document.Document doc2 = new Lucene.Document.Document();
                doc2.Add(idField);
                writer.AddDocument(doc2);
            }
            else
            {
                long value = norms[j++];
                dvField.SetLongValue(value);
                // only empty fields may have 0 as a norm
                indexedField.SetStringValue(value == 0 ? "" : "a");
                writer.AddDocument(doc);
            }

            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 20);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        writer.Commit();
        // compare
        Lucene.Index.DirectoryReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        CheckNormsVsDocValues(ir);
        ir.Dispose();
        writer.ForceMerge(1);
        // compare again
        ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        CheckNormsVsDocValues(ir);
        writer.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    private void CheckNormsVsDocValues(IndexReader ir)
    {
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            NumericDocValues expected = r.GetNumericDocValues("dv");
            NumericDocValues actual = r.GetNormValues("indexed");
            AssertEquals(expected == null, actual == null);
            if (expected != null)
            {
                for (int d = expected.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS; d = expected.NextDoc())
                {
                    AssertEquals(d, actual.NextDoc());
                    AssertEquals("doc " + d, expected.LongValue(), actual.LongValue());
                }

                AssertEquals(NO_MORE_DOCS, actual.NextDoc());
                // Now check bulk fetching
                expected = r.GetNumericDocValues("dv");
                actual = r.GetNormValues("indexed");
                int[] docs = new int[16];
                long[] expectedValues = new long[16];
                long[] actualValues = new long[16];
                for (int doc = -1; doc < r.MaxDoc();)
                {
                    int size = 0;
                    for (int j = 0; j < docs.Length; ++j)
                    {
                        doc += 1 + (j & 0x03);
                        if (doc >= r.MaxDoc())
                        {
                            break;
                        }

                        docs[size++] = doc;
                    }

                    expected.LongValues(size, docs, expectedValues, size);
                    actual.LongValues(size, docs, actualValues, size);
                    AssertArrayEquals(expectedValues, actualValues);
                }
            }
        }
    }

    internal class CannedNormSimilarity : Similarity
    {
        internal readonly long[] norms;
        internal int index = 0;
        internal CannedNormSimilarity(long[] norms)
        {
            this.norms = norms;
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            if (!(state.GetLength() > 0))
                throw new InvalidOperationException("state.GetLength()>0");
            while (true)
            {
                long norm = norms[index++];
                if (norm != 0)
                {
                    return norm;
                }
            }
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    protected override void AddRandomFields(Lucene.Document.Document doc)
    {
        // TODO: improve
        doc.Add(new TextField("foobar", TestUtil.RandomSimpleString(Random()), Field.Store.NO));
    }

    public override void TestMergeStability()
    {
        // TODO: can we improve this base test to just have subclasses declare the extensions to check,
        // rather than a blacklist to exclude? we need to index stuff to get norms, but we dont care
        // about testing
        // the PFs actually doing that...
        AssumeTrue("The MockRandom PF randomizes content on the fly, so we can't check it", false);
    }

    // TODO: test thread safety (e.g. across different fields) explicitly here
    /*
     * LUCENE-6006: Tests undead norms.
     *                                 .....
     *                             C C  /
     *                            /<   /
     *             ___ __________/_#__=o
     *            /(- /(\_\________   \
     *            \ ) \ )_      \o     \
     *            /|\ /|\       |'     |
     *                          |     _|
     *                          /o   __\
     *                         / '     |
     *                        / /      |
     *                       /_/\______|
     *                      (   _(    <
     *                       \    \    \
     *                        \    \    |
     *                         \____\____\
     *                         ____\_\__\_\
     *                       /`   /`     o\
     *                       |___ |_______|
     *
     */
    public virtual void TestUndeadNorms()
    {
        Lucene.Store.Directory dir = ApplyCreatedVersionMajor(NewDirectory());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(500);
        IList<int> toDelete = new List<int>();
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "" + i, Field.Store.NO));
            if (Random().NextInt(5) == 1)
            {
                toDelete.Add(i);
                doc.Add(new TextField("content", "some content", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        foreach (int id in toDelete)
        {
            w.DeleteDocuments(new Term("id", "" + id));
        }

        w.ForceMerge(1);
        IndexReader r = MaybeWrapWithMergingReader(w.GetReader());
        AssertFalse(r.HasDeletions());
        // Confusingly, norms should exist, and should all be 0, even though we deleted all docs that
        // had the field "content".  They should not
        // be undead:
        NumericDocValues norms = MultiDocValues.GetNormValues(r, "content");
        AssertNotNull(norms);
        if (CodecSupportsSparsity())
        {
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, norms.NextDoc());
        }
        else
        {
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                AssertEquals(i, norms.NextDoc());
                AssertEquals(0, norms.LongValue());
            }
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestThreads()
    {
        float density = CodecSupportsSparsity() == false || Random().NextBoolean() ? 1F : Random().NextFloat();
        int numDocs = AtLeast(500);
        FixedBitSet docsWithField = new FixedBitSet(numDocs);
        int numDocsWithField = Math.Max(1, (int)((density * numDocs)));
        if (numDocsWithField == numDocs)
        {
            docsWithField.Set(0, numDocs);
        }
        else
        {
            int i = 0;
            while (i < numDocsWithField)
            {
                int subdoc = Random().NextInt(numDocs);
                if (docsWithField[subdoc] == false)
                {
                    docsWithField.Set(subdoc);
                    ++i;
                }
            }
        }

        long[] norms = new long[numDocsWithField];
        for (int i = 0; i < numDocsWithField; i++)
        {
            norms[i] = Random().NextLong();
        }

        Lucene.Store.Directory dir = ApplyCreatedVersionMajor(NewDirectory());
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        conf.SetSimilarity(new CannedNormSimilarity(norms));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field indexedField = new TextField("indexed", "", Field.Store.NO);
        Lucene.Document.Field dvField = new NumericDocValuesField("dv", 0);
        doc.Add(idField);
        doc.Add(indexedField);
        doc.Add(dvField);
        for (int i = 0, j = 0; i < numDocs; i++)
        {
            idField.SetStringValue(Convert.ToString(i));
            if (docsWithField[i] == false)
            {
                Lucene.Document.Document doc2 = new Lucene.Document.Document();
                doc2.Add(idField);
                writer.AddDocument(doc2);
            }
            else
            {
                long value = norms[j++];
                dvField.SetLongValue(value);
                indexedField.SetStringValue(value == 0 ? "" : "a");
                writer.AddDocument(doc);
            }

            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(writer.GetReader());
        writer.Dispose();
        int numThreads = TestUtil.NextInt(Random(), 3, 30);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CountDownLatch latch = new CountDownLatch(1);
        for (int i = 0; i < numThreads; ++i)
        {
            threads[i] = new ThreadWrapper(new AnonymousRunnable(reader, latch, this).Run);
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Start();
        }

        latch.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousRunnable/* : Runnable*/
    {
        private DirectoryReader reader;
        private CountDownLatch latch;
        private readonly BaseNormsFormatTestCase pclass;
        public AnonymousRunnable(DirectoryReader reader, CountDownLatch latch, BaseNormsFormatTestCase pclass)
        {
            this.reader = reader;
            this.latch = latch;
            this.pclass = pclass;
        }

        public void Run()
        {
            try
            {
                latch.Await();
                this.pclass.CheckNormsVsDocValues(reader);
                TestUtil.CheckReader(reader);
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }
    }

    public virtual void TestIndependentIterators()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        CannedNormSimilarity sim = new CannedNormSimilarity(new long[] { 42, 10, 20 });
        conf.SetSimilarity(sim);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field indexedField = new TextField("indexed", "a", Field.Store.NO);
        doc.Add(indexedField);
        for (int i = 0; i < 3; ++i)
        {
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        LeafReader r = GetOnlyLeafReader(MaybeWrapWithMergingReader(writer.GetReader()));
        NumericDocValues n1 = r.GetNormValues("indexed");
        NumericDocValues n2 = r.GetNormValues("indexed");
        AssertEquals(0, n1.NextDoc());
        AssertEquals(42, n1.LongValue());
        AssertEquals(1, n1.NextDoc());
        AssertEquals(10, n1.LongValue());
        AssertEquals(0, n2.NextDoc());
        AssertEquals(42, n2.LongValue());
        AssertEquals(1, n2.NextDoc());
        AssertEquals(10, n2.LongValue());
        AssertEquals(2, n2.NextDoc());
        AssertEquals(20, n2.LongValue());
        AssertEquals(2, n1.NextDoc());
        AssertEquals(20, n1.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, n1.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, n2.NextDoc());
        IOUtils.Dispose(r, writer, dir);
    }

    public virtual void TestIndependentSparseIterators()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        CannedNormSimilarity sim = new CannedNormSimilarity(new long[] { 42, 10, 20 });
        conf.SetSimilarity(sim);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field indexedField = new TextField("indexed", "a", Field.Store.NO);
        doc.Add(indexedField);
        Lucene.Document.Document emptyDoc = new Lucene.Document.Document();
        for (int i = 0; i < 3; ++i)
        {
            writer.AddDocument(doc);
            writer.AddDocument(emptyDoc);
        }

        writer.ForceMerge(1);
        LeafReader r = GetOnlyLeafReader(MaybeWrapWithMergingReader(writer.GetReader()));
        NumericDocValues n1 = r.GetNormValues("indexed");
        NumericDocValues n2 = r.GetNormValues("indexed");
        AssertEquals(0, n1.NextDoc());
        AssertEquals(42, n1.LongValue());
        AssertEquals(2, n1.NextDoc());
        AssertEquals(10, n1.LongValue());
        AssertEquals(0, n2.NextDoc());
        AssertEquals(42, n2.LongValue());
        AssertEquals(2, n2.NextDoc());
        AssertEquals(10, n2.LongValue());
        AssertEquals(4, n2.NextDoc());
        AssertEquals(20, n2.LongValue());
        AssertEquals(4, n1.NextDoc());
        AssertEquals(20, n1.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, n1.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, n2.NextDoc());
        IOUtils.Dispose(r, writer, dir);
    }
}