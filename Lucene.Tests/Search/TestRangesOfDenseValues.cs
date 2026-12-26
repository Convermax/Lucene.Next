using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: where every document has a value, ranges are compared by the block without a skip index too. Whatever way the values are stored, and
/// whatever stands beside the range, the hits are those of a look at each document.
/// </summary>
public class TestRangesOfDenseValues : LuceneTestCase
{
    private static readonly string[] Fields = ["any", "few", "same", "steps", "negative", "large", "some"];

    public virtual void TestRandomRanges()
    {
        using Directory dir = NewDirectory();
        int count = AtLeast(9000);
        using IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            Codec = TestUtil.GetDefaultCodec(),
            MergePolicy = NoMergePolicy.Instance,
            MaxBufferedDocs = Random().NextBoolean() ? count : TestUtil.NextInt(Random(), 1000, count),
            RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush
        });
        long[][] values = new long[Fields.Length][];
        for (int f = 0; f < Fields.Length; f++)
            values[f] = new long[count];
        int[] brands = new int[count];
        long step = TestUtil.NextInt(Random(), 2, 1000), least = TestUtil.NextLong(Random(), -5000, 5000);
        long[] table = [-70, 3, 900, 77_777, long.MaxValue];
        for (int doc = 0; doc < count; doc++)
        {
            values[0][doc] = Random().NextInt(100_000);
            values[1][doc] = table[Random().NextInt(table.Length)];
            values[2][doc] = 42;
            values[3][doc] = least + step * Random().NextInt(3000);
            values[4][doc] = Random().NextInt(1000) - 500;
            values[5][doc] = Random().NextLong();
            values[6][doc] = Random().NextInt(100);
            brands[doc] = Random().NextInt(300);
            Document document = new Document();
            for (int f = 0; f < Fields.Length; f++)
            {
                // the last field is not in every document
                if (f < Fields.Length - 1 || doc % 3 != 0)
                    document.Add(new NumericDocValuesField(Fields[f], values[f][doc]));
            }

            document.Add(new SortedDocValuesField("brand", new BytesRef(Brand(brands[doc]))));
            document.Add(new StringField("tenth", (doc % 10).ToString(), Field.Store.No));
            document.Add(new StringField("rare", (doc % 700).ToString(), Field.Store.No));
            writer.AddDocument(document);
        }

        bool deleted = Random().NextBoolean();
        if (deleted)
            writer.DeleteDocuments(new Term("tenth", "7"));
        using DirectoryReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = new IndexSearcher(reader) { QueryCache = null };
        for (int round = 0; round < 300; round++)
        {
            int f = Random().NextInt(Fields.Length + 1);
            Query range;
            Func<int, bool> matches;
            if (f == Fields.Length)
            {
                int a = Random().NextInt(300), b = Random().NextInt(300), min = Math.Min(a, b), max = Math.Max(a, b);
                range = SortedDocValuesField.NewSlowRangeQuery("brand", new BytesRef(Brand(min)), new BytesRef(Brand(max)), true, true);
                matches = doc => brands[doc] >= min && brands[doc] <= max;
            }
            else
            {
                long a = Bound(values[f]), b = Bound(values[f]), min = Math.Min(a, b), max = Math.Max(a, b);
                range = NumericDocValuesField.NewSlowRangeQuery(Fields[f], min, max);
                matches = doc => values[f][doc] >= min && values[f][doc] <= max && (f < Fields.Length - 1 || doc % 3 != 0);
            }

            Check(searcher, range, doc => matches(doc) && !(deleted && doc % 10 == 7), count);
            string digit = Random().NextInt(10).ToString();
            Query both = new BooleanQuery.Builder().Add(range, Occur.Filter).Add(new TermQuery(new Term("tenth", digit)), Occur.Filter).Build();
            Check(searcher, both, doc => matches(doc) && doc % 10 == int.Parse(digit) && !(deleted && doc % 10 == 7), count);
            Query withRare = new BooleanQuery.Builder().Add(range, Occur.Must).Add(new TermQuery(new Term("rare", "5")), Occur.Must).Build();
            Check(searcher, withRare, doc => matches(doc) && doc % 700 == 5 && !(deleted && doc % 10 == 7), count);
            Query two = new BooleanQuery.Builder().Add(range, Occur.Filter).Add(NumericDocValuesField.NewSlowRangeQuery("any", 20_000, 70_000), Occur.Filter).Build();
            Check(searcher, two, doc => matches(doc) && values[0][doc] is >= 20_000 and <= 70_000 && !(deleted && doc % 10 == 7), count);
        }
    }

    private static string Brand(int number) => "brand" + number.ToString("000");

    private static long Bound(long[] values) => Random().NextInt(10) switch
    {
        0 => long.MinValue,
        1 => long.MaxValue,
        2 => 0,
        _ => values[Random().NextInt(values.Length)]
    };

    // nothing is merged, so the documents keep their numbers
    private static void Check(IndexSearcher searcher, Query query, Func<int, bool> matches, int count)
    {
        FixedBitSet found = new FixedBitSet(count);
        foreach (ScoreDoc hit in searcher.Search(query, count).ScoreDocs)
            found.Set(hit.Doc);
        int expected = 0;
        for (int doc = 0; doc < count; doc++)
        {
            bool match = matches(doc);
            AssertEquals(query + ", document " + doc, match, found[doc]);
            expected += match ? 1 : 0;
        }

        AssertEquals(expected, searcher.Count(query));
    }
}
