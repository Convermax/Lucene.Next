using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Search;
public class TestBaseRangeFilter : LuceneTestCase
{
    public static readonly bool F = false;
    public static readonly bool T = true;
    /// <summary>
    /// Collation interacts badly with hyphens -- collation produces different ordering than Unicode
    /// code-point ordering -- so two indexes are created: one which can't have negative random
    /// integers, for testing collated ranges, and the other which can have negative random integers,
    /// for all other tests.
    /// </summary>
    internal class TestIndex
    {
        internal int maxR;
        internal int minR;
        internal bool allowNegativeRandomInts;
        internal Org.Apache.Lucene.Store.Directory index;
        internal TestIndex(Random random, int minR, int maxR, bool allowNegativeRandomInts)
        {
            this.minR = minR;
            this.maxR = maxR;
            this.allowNegativeRandomInts = allowNegativeRandomInts;
            index = NewDirectory(random);
        }
    }

    internal static IndexReader signedIndexReader;
    internal static IndexReader unsignedIndexReader;
    internal static TestIndex signedIndexDir;
    internal static TestIndex unsignedIndexDir;
    internal static int minId = 0;
    internal static int maxId;
    internal static readonly int intLength = Convert.ToString(int.MaxValue).Length();
    /// <summary>
    /// a simple padding function that should work with any int
    /// </summary>
    public static string Pad(int n)
    {
        StringBuilder b = new StringBuilder(40);
        string p = "0";
        if (n < 0)
        {
            p = "-";
            n = int.MaxValue + n + 1;
        }

        b.Append(p);
        string s = Convert.ToString(n);
        for (int i = s.Length(); i <= intLength; i++)
        {
            b.Append("0");
        }

        b.Append(s);
        return b.ToString();
    }

    public static void BeforeClassBaseTestRangeFilter()
    {
        maxId = AtLeast(500);
        signedIndexDir = new TestIndex(Random(), int.MaxValue, int.MinValue, true);
        unsignedIndexDir = new TestIndex(Random(), int.MaxValue, 0, false);
        signedIndexReader = Build(Random(), signedIndexDir);
        unsignedIndexReader = Build(Random(), unsignedIndexDir);
    }

    public static void AfterClassBaseTestRangeFilter()
    {
        signedIndexReader.Dispose();
        unsignedIndexReader.Dispose();
        signedIndexDir.index.Dispose();
        unsignedIndexDir.index.Dispose();
        signedIndexReader = null;
        unsignedIndexReader = null;
        signedIndexDir = null;
        unsignedIndexDir = null;
    }

    private static IndexReader Build(Random random, TestIndex index)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field idField = NewStringField(random, "id", "", Field.Store.YES);
        Org.Apache.Lucene.Document.Field idDVField = new SortedDocValuesField("id", new BytesRef());
        Org.Apache.Lucene.Document.Field intIdField = new IntPoint("id_int", 0);
        Org.Apache.Lucene.Document.Field intDVField = new NumericDocValuesField("id_int", 0);
        Org.Apache.Lucene.Document.Field floatIdField = new FloatPoint("id_float", 0);
        Org.Apache.Lucene.Document.Field floatDVField = new NumericDocValuesField("id_float", 0);
        Org.Apache.Lucene.Document.Field longIdField = new LongPoint("id_long", 0);
        Org.Apache.Lucene.Document.Field longDVField = new NumericDocValuesField("id_long", 0);
        Org.Apache.Lucene.Document.Field doubleIdField = new DoublePoint("id_double", 0);
        Org.Apache.Lucene.Document.Field doubleDVField = new NumericDocValuesField("id_double", 0);
        Org.Apache.Lucene.Document.Field randField = NewStringField(random, "rand", "", Field.Store.YES);
        Org.Apache.Lucene.Document.Field randDVField = new SortedDocValuesField("rand", new BytesRef());
        Org.Apache.Lucene.Document.Field bodyField = NewStringField(random, "body", "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field bodyDVField = new SortedDocValuesField("body", new BytesRef());
        doc.Add(idField);
        doc.Add(idDVField);
        doc.Add(intIdField);
        doc.Add(intDVField);
        doc.Add(floatIdField);
        doc.Add(floatDVField);
        doc.Add(longIdField);
        doc.Add(longDVField);
        doc.Add(doubleIdField);
        doc.Add(doubleDVField);
        doc.Add(randField);
        doc.Add(randDVField);
        doc.Add(bodyField);
        doc.Add(bodyDVField);
        RandomIndexWriter writer = new RandomIndexWriter(random, index.index, NewIndexWriterConfig(random, new MockAnalyzer(random)).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(TestUtil.NextInt(random, 50, 1000)).SetMergePolicy(NewLogMergePolicy()));
        TestUtil.ReduceOpenFiles(writer.w);
        while (true)
        {
            int minCount = 0;
            int maxCount = 0;
            for (int d = minId; d <= maxId; d++)
            {
                idField.SetStringValue(Pad(d));
                idDVField.SetBytesValue(new BytesRef(Pad(d)));
                intIdField.SetIntValue(d);
                intDVField.SetLongValue(d);
                floatIdField.SetFloatValue(d);
                floatDVField.SetLongValue(Float.FloatToRawIntBits(d));
                longIdField.SetLongValue(d);
                longDVField.SetLongValue(d);
                doubleIdField.SetDoubleValue(d);
                doubleDVField.SetLongValue(BitConverter.DoubleToRawInt64Bits(d));
                int r = index.allowNegativeRandomInts ? random.NextInt() : random.NextInt(int.MaxValue);
                if (index.maxR < r)
                {
                    index.maxR = r;
                    maxCount = 1;
                }
                else if (index.maxR == r)
                {
                    maxCount++;
                }

                if (r < index.minR)
                {
                    index.minR = r;
                    minCount = 1;
                }
                else if (r == index.minR)
                {
                    minCount++;
                }

                randField.SetStringValue(Pad(r));
                randDVField.SetBytesValue(new BytesRef(Pad(r)));
                bodyField.SetStringValue("body");
                bodyDVField.SetBytesValue(new BytesRef("body"));
                writer.AddDocument(doc);
            }

            if (minCount == 1 && maxCount == 1)
            {
                // our subclasses rely on only 1 doc having the min or
                // max, so, we loop until we satisfy that.  it should be
                // exceedingly rare (Yonik calculates 1 in ~429,000)
                // times) that this loop requires more than one try:
                IndexReader ir = writer.GetReader();
                writer.Dispose();
                return ir;
            }

            // try again
            writer.DeleteAll();
        }
    }

    public virtual void TestPad()
    {
        int[] tests = new int[]
        {
            -9999999,
            -99560,
            -100,
            -3,
            -1,
            0,
            3,
            9,
            10,
            1000,
            999999999
        };
        for (int i = 0; i < tests.Length - 1; i++)
        {
            int a = tests[i];
            int b = tests[i + 1];
            string aa = Pad(a);
            string bb = Pad(b);
            string label = a + ":" + aa + " vs " + b + ":" + bb;
            AssertEquals("length of " + label, aa.Length(), bb.Length());
            AssertTrue("compare less than " + label, aa.CompareTo(bb) < 0);
        }
    }
}