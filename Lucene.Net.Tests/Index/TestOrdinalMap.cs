using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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
public class TestOrdinalMap : LuceneTestCase
{
    private static readonly Org.Apache.Lucene.Document.Field ORDINAL_MAP_OWNER_FIELD;
    static TestOrdinalMap()
    {
        try
        {
            ORDINAL_MAP_OWNER_FIELD = typeof(OrdinalMap).GetDeclaredField("owner");
        }
        catch (Exception e)
        {
            throw new Exception(e);
        }
    }

    private static readonly RamUsageTester.Accumulator ORDINAL_MAP_ACCUMULATOR = new AnonymousAccumulator();
    private sealed class AnonymousAccumulator : RamUsageTester.Accumulator
    {
        public long AccumulateObject(object o, long shallowSize, java.util.Map<Org.Apache.Lucene.Document.Field, object> fieldValues, java.util.Collection<object> queue)
        {
            if (o == LongValues.ZEROES || o == LongValues.IDENTITY || o == PackedInts.NullReader.ForCount(PackedLongValues.DEFAULT_PAGE_SIZE))
            {
                return 0L;
            }

            if (o is OrdinalMap)
            {
                fieldValues = new Dictionary(fieldValues);
                fieldValues.Remove(ORDINAL_MAP_OWNER_FIELD);
            }

            return base.AccumulateObject(o, shallowSize, fieldValues, queue);
        }
    }

    public virtual void TestRamBytesUsed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig cfg = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat()));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, cfg);
        int maxDoc = TestUtil.NextInt(Random(), 10, 1000);
        int maxTermLength = TestUtil.NextInt(Random(), 1, 4);
        for (int i = 0; i < maxDoc; ++i)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                d.Add(new SortedDocValuesField("sdv", new BytesRef(TestUtil.RandomSimpleString(Random(), maxTermLength))));
            }

            int numSortedSet = Random().NextInt(3);
            for (int j = 0; j < numSortedSet; ++j)
            {
                d.Add(new SortedSetDocValuesField("ssdv", new BytesRef(TestUtil.RandomSimpleString(Random(), maxTermLength))));
            }

            iw.AddDocument(d);
            if (Rarely())
            {
                iw.GetReader().Dispose();
            }
        }

        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = iw.GetReader();
        SortedDocValues sdv = MultiDocValues.GetSortedValues(r, "sdv");
        if (sdv is MultiDocValues.MultiSortedDocValues)
        {
            OrdinalMap map = ((MultiDocValues.MultiSortedDocValues)(sdv)).mapping;
            AssertEquals(RamUsageTester.RamUsed(map, ORDINAL_MAP_ACCUMULATOR), map.RamBytesUsed());
        }

        SortedSetDocValues ssdv = MultiDocValues.GetSortedSetValues(r, "ssdv");
        if (ssdv is MultiDocValues.MultiSortedSetDocValues)
        {
            OrdinalMap map = ((MultiDocValues.MultiSortedSetDocValues)(ssdv)).mapping;
            AssertEquals(RamUsageTester.RamUsed(map, ORDINAL_MAP_ACCUMULATOR), map.RamBytesUsed());
        }

        iw.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests the case where one segment contains all of the global ords. In this case, we apply a
    /// small optimization and hardcode the first segment indices and global ord deltas as all zeroes.
    /// </summary>
    public virtual void TestOneSegmentWithAllValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig cfg = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat())).SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, cfg);
        int numTerms = 1000;
        for (int i = 0; i < numTerms; ++i)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            string term = String.ValueOf(i);
            d.Add(new SortedDocValuesField("sdv", new BytesRef(term)));
            iw.AddDocument(d);
        }

        iw.ForceMerge(1);
        for (int i = 0; i < 10; ++i)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            string term = String.ValueOf(Random().NextInt(numTerms));
            d.Add(new SortedDocValuesField("sdv", new BytesRef(term)));
            iw.AddDocument(d);
        }

        iw.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(iw);
        SortedDocValues sdv = MultiDocValues.GetSortedValues(r, "sdv");
        AssertNotNull(sdv);
        AssertTrue(sdv is MultiDocValues.MultiSortedDocValues);
        // Check that the optimization kicks in.
        OrdinalMap map = ((MultiDocValues.MultiSortedDocValues)(sdv)).mapping;
        AssertEquals(LongValues.ZEROES, map.firstSegments);
        AssertEquals(LongValues.ZEROES, map.globalOrdDeltas);
        // Check the map's basic behavior.
        AssertEquals(numTerms, (int)(map.GetValueCount()));
        for (int i = 0; i < numTerms; i++)
        {
            AssertEquals(0, map.GetFirstSegmentNumber(i));
            AssertEquals(i, map.GetFirstSegmentOrd(i));
        }

        iw.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}