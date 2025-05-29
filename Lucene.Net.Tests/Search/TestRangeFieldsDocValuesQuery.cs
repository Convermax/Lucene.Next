using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Search;
public class TestRangeFieldsDocValuesQuery : LuceneTestCase
{
    public virtual void TestDoubleRangeDocValuesIntersectsQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int iters = AtLeast(10);
        double[] min = new[]
        {
            112.7,
            296.0,
            512.4
        };
        double[] max = new[]
        {
            119.3,
            314.8,
            524.3
        };
        for (int i = 0; i < iters; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new DoubleRangeDocValuesField("dv", min, max));
            iw.AddDocument(doc);
        }

        iw.Commit();
        double[] nonMatchingMin = new[]
        {
            256.7,
            296.0,
            532.4
        };
        double[] nonMatchingMax = new[]
        {
            259.3,
            364.8,
            534.3
        };
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new DoubleRangeDocValuesField("dv", nonMatchingMin, nonMatchingMax));
        iw.AddDocument(doc);
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        double[] lowRange = new[]
        {
            111.3,
            294.4,
            517.4
        };
        double[] highRange = new[]
        {
            116.7,
            319.4,
            533.0
        };
        Query query = DoubleRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange, highRange);
        AssertEquals(searcher.Count(query), iters);
        double[] lowRange2 = new[]
        {
            116.3,
            299.3,
            517.0
        };
        double[] highRange2 = new[]
        {
            121.0,
            317.1,
            531.2
        };
        query = DoubleRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange2, highRange2);
        AssertEquals(searcher.Count(query), iters);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntRangeDocValuesIntersectsQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int iters = AtLeast(10);
        int[] min = new[]
        {
            3,
            11,
            17
        };
        int[] max = new[]
        {
            27,
            35,
            49
        };
        for (int i = 0; i < iters; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new IntRangeDocValuesField("dv", min, max));
            iw.AddDocument(doc);
        }

        int[] min2 = new[]
        {
            11,
            19,
            27
        };
        int[] max2 = new[]
        {
            29,
            38,
            56
        };
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntRangeDocValuesField("dv", min2, max2));
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        int[] lowRange = new[]
        {
            6,
            16,
            19
        };
        int[] highRange = new[]
        {
            29,
            41,
            42
        };
        Query query = IntRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange, highRange);
        AssertEquals(searcher.Count(query), iters);
        int[] lowRange2 = new[]
        {
            2,
            9,
            18
        };
        int[] highRange2 = new[]
        {
            25,
            34,
            41
        };
        query = IntRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange2, highRange2);
        AssertEquals(searcher.Count(query), iters);
        int[] lowRange3 = new[]
        {
            101,
            121,
            153
        };
        int[] highRange3 = new[]
        {
            156,
            127,
            176
        };
        query = IntRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange3, highRange3);
        AssertEquals(searcher.Count(query), 0);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongRangeDocValuesIntersectQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int iters = AtLeast(10);
        long[] min = new[]
        {
            31,
            15,
            2
        };
        long[] max = new[]
        {
            95,
            27,
            4
        };
        for (int i = 0; i < iters; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new LongRangeDocValuesField("dv", min, max));
            iw.AddDocument(doc);
        }

        long[] min2 = new[]
        {
            101,
            124,
            137
        };
        long[] max2 = new[]
        {
            138,
            145,
            156
        };
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LongRangeDocValuesField("dv", min2, max2));
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        long[] lowRange = new[]
        {
            6,
            12,
            1
        };
        long[] highRange = new[]
        {
            34,
            24,
            3
        };
        Query query = LongRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange, highRange);
        AssertEquals(searcher.Count(query), iters);
        long[] lowRange2 = new[]
        {
            32,
            18,
            3
        };
        long[] highRange2 = new[]
        {
            96,
            29,
            5
        };
        query = LongRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange2, highRange2);
        AssertEquals(searcher.Count(query), iters);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloatRangeDocValuesIntersectQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int iters = AtLeast(10);
        float[] min = new[]
        {
            3.7F,
            11.0F,
            33.4F
        };
        float[] max = new[]
        {
            8.3F,
            21.6F,
            59.8F
        };
        for (int i = 0; i < iters; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new FloatRangeDocValuesField("dv", min, max));
            iw.AddDocument(doc);
        }

        float[] nonMatchingMin = new[]
        {
            11.4F,
            29.7F,
            102.4F
        };
        float[] nonMatchingMax = new[]
        {
            17.6F,
            37.2F,
            160.2F
        };
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FloatRangeDocValuesField("dv", nonMatchingMin, nonMatchingMax));
        iw.AddDocument(doc);
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        float[] lowRange = new[]
        {
            1.2F,
            8.3F,
            21.4F
        };
        float[] highRange = new[]
        {
            6.0F,
            17.6F,
            47.1F
        };
        Query query = FloatRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange, highRange);
        AssertEquals(searcher.Count(query), iters);
        float[] lowRange2 = new[]
        {
            6.1F,
            17.0F,
            31.3F
        };
        float[] highRange2 = new[]
        {
            14.2F,
            23.4F,
            61.1F
        };
        query = FloatRangeDocValuesField.NewSlowIntersectsQuery("dv", lowRange2, highRange2);
        AssertEquals(searcher.Count(query), iters);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        double[] doubleMin = new[]
        {
            112.7,
            296.0,
            512.4F
        };
        double[] doubleMax = new[]
        {
            119.3,
            314.8,
            524.3F
        };
        Query q1 = DoubleRangeDocValuesField.NewSlowIntersectsQuery("foo", doubleMin, doubleMax);
        AssertEquals("foo:[[112.7, 296.0, 512.4000244140625] TO [119.3, 314.8, 524.2999877929688]]", q1.ToString());
        int[] intMin = new[]
        {
            3,
            11,
            17
        };
        int[] intMax = new[]
        {
            27,
            35,
            49
        };
        Query q2 = IntRangeDocValuesField.NewSlowIntersectsQuery("foo", intMin, intMax);
        AssertEquals("foo:[[3, 11, 17] TO [27, 35, 49]]", q2.ToString());
        float[] floatMin = new[]
        {
            3.7F,
            11.0F,
            33.4F
        };
        float[] floatMax = new[]
        {
            8.3F,
            21.6F,
            59.8F
        };
        Query q3 = FloatRangeDocValuesField.NewSlowIntersectsQuery("foo", floatMin, floatMax);
        AssertEquals("foo:[[3.7, 11.0, 33.4] TO [8.3, 21.6, 59.8]]", q3.ToString());
        long[] longMin = new[]
        {
            101,
            124,
            137
        };
        long[] longMax = new[]
        {
            138,
            145,
            156
        };
        Query q4 = LongRangeDocValuesField.NewSlowIntersectsQuery("foo", longMin, longMax);
        AssertEquals("foo:[[101, 124, 137] TO [138, 145, 156]]", q4.ToString());
    }

    public virtual void TestNoData()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "abc", Store.NO));
        iw.AddDocument(doc);
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        // test on field that doesn't exist
        Query q1 = LongRangeDocValuesField.NewSlowIntersectsQuery("bar", new long[] { 20 }, new long[] { 27 });
        TopDocs r = searcher.Search(q1, 10);
        AssertEquals(0, r.totalHits.Value());
        // test on field of wrong type
        Query q2 = LongRangeDocValuesField.NewSlowIntersectsQuery("foo", new long[] { 20 }, new long[] { 27 });
        ExpectThrows(typeof(InvalidOperationException), (() => searcher.Search(q2, 10)));
        reader.Dispose();
        dir.Dispose();
    }
}