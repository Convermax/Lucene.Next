using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Index;

public class TestOrdinalMap : LuceneTestCase
{
    private static readonly System.Reflection.FieldInfo OrdinalMapOwnerField;
    static TestOrdinalMap()
    {
        try
        {
            OrdinalMapOwnerField = typeof(OrdinalMap).GetField(nameof(OrdinalMap.Owner));
        }
        catch (Exception e)
        {
            throw new Exception(nameof(Exception), e);
        }
    }

    private static readonly RamUsageTester.Accumulator OrdinalMapAccumulator = new AnonymousAccumulator();
    private sealed class AnonymousAccumulator : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            if (o == LongValues.Zeroes || o == LongValues.Identity || o == PackedInts.NullReader.ForCount(PackedLongValues.DefaultPageSize))
            {
                return 0L;
            }

            if (o is OrdinalMap)
            {
                fieldValues = new Dictionary<System.Reflection.FieldInfo, object>(fieldValues);
                fieldValues.Remove(OrdinalMapOwnerField);
            }

            return base.AccumulateObject(o, shallowSize, fieldValues, queue);
        }
    }

    public virtual void TestRamBytesUsed()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig cfg = new IndexWriterConfig(new MockAnalyzer(Random())) { Codec = TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat()) };
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, cfg);
        int maxDoc = TestUtil.NextInt(Random(), 10, 1000);
        int maxTermLength = TestUtil.NextInt(Random(), 1, 4);
        for (int i = 0; i < maxDoc; ++i)
        {
            Document d = new Document();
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
        DirectoryReader r = iw.GetReader();
        SortedDocValues sdv = MultiDocValues.GetSortedValues(r, "sdv");
        if (sdv is MultiDocValues.MultiSortedDocValues)
        {
            OrdinalMap map = ((MultiDocValues.MultiSortedDocValues)sdv).Mapping;
            AssertEquals(RamUsageTester.RamUsed(map, OrdinalMapAccumulator), map.RamBytesUsed);
        }

        SortedSetDocValues ssdv = MultiDocValues.GetSortedSetValues(r, "ssdv");
        if (ssdv is MultiDocValues.MultiSortedSetDocValues)
        {
            OrdinalMap map = ((MultiDocValues.MultiSortedSetDocValues)ssdv).Mapping;
            AssertEquals(RamUsageTester.RamUsed(map, OrdinalMapAccumulator), map.RamBytesUsed);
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
        Directory dir = NewDirectory();
        IndexWriterConfig cfg = new IndexWriterConfig(new MockAnalyzer(Random())) { Codec = TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat()), MergePolicy = NoMergePolicy.Instance };
        IndexWriter iw = new IndexWriter(dir, cfg);
        int numTerms = 1000;
        for (int i = 0; i < numTerms; ++i)
        {
            Document d = new Document();
            string term = Convert.ToString(i);
            d.Add(new SortedDocValuesField("sdv", new BytesRef(term)));
            iw.AddDocument(d);
        }

        iw.ForceMerge(1);
        for (int i = 0; i < 10; ++i)
        {
            Document d = new Document();
            string term = Convert.ToString(Random().NextInt(numTerms));
            d.Add(new SortedDocValuesField("sdv", new BytesRef(term)));
            iw.AddDocument(d);
        }

        iw.Commit();
        DirectoryReader r = DirectoryReader.Open(iw);
        SortedDocValues sdv = MultiDocValues.GetSortedValues(r, "sdv");
        AssertNotNull(sdv);
        AssertTrue(sdv is MultiDocValues.MultiSortedDocValues);
        // Check that the optimization kicks in.
        OrdinalMap map = ((MultiDocValues.MultiSortedDocValues)sdv).Mapping;
        AssertEquals(LongValues.Zeroes, map.firstSegments);
        AssertEquals(LongValues.Zeroes, map.globalOrdDeltas);
        // Check the map's basic behavior.
        AssertEquals(numTerms, (int)map.ValueCount);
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
