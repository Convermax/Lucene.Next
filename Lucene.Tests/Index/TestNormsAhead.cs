using Lucene.Documents;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

/// <summary>
/// Our own, Java has no such class: in whatever steps the documents come, the norms in memory are those that the iterator gives.
/// </summary>
public class TestNormsAhead : LuceneTestCase
{
    public virtual void TestEveryDocument()
    {
        Check(TestUtil.NextInt(Random(), 2, 6000), doc => true);
    }

    public virtual void TestSomeDocuments()
    {
        int percent = TestUtil.NextInt(Random(), 1, 99);
        Check(TestUtil.NextInt(Random(), 5000, 20_000), doc => doc < 2 || Random().NextInt(100) < percent);
    }

    public virtual void TestRunsOfDocuments()
    {
        int left = 0;
        bool has = false;
        Check(TestUtil.NextInt(Random(), 5000, 20_000), doc =>
        {
            if (left-- == 0)
            {
                left = Random().NextInt(200);
                has = !has;
            }

            return has;
        });
    }

    public virtual void TestSoFewDocumentsThatTheirNumbersAreListed()
    {
        int first = TestUtil.NextInt(Random(), 0, 3000), count = TestUtil.NextInt(Random(), 2, 3000), percent = TestUtil.NextInt(Random(), 50, 100);
        Check(8000, doc => doc == first || doc > first && doc < first + count && Random().NextInt(100) < percent);
    }

    public virtual void TestWholeBlock()
    {
        Check((1 << 16) + 3000, doc => doc < 1 << 16 || Random().NextInt(3) == 0);
    }

    private static void Check(int count, Func<int, bool> has)
    {
        using Directory dir = NewDirectory();
        var type = new FieldType { IndexOptions = IndexOptions.Docs, OmitNorms = false };
        type.Freeze();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.Codec = TestUtil.GetDefaultCodec();
        config.Similarity = new AnyNorm(Random());
        config.MaxBufferedDocs = count + 1;
        config.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        using (var writer = new IndexWriter(dir, config))
        {
            for (int i = 0; i < count; i++)
            {
                var doc = new Document();
                if (has(i))
                {
                    doc.Add(new Field("field", "a", type));
                }

                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leaf = GetOnlyLeafReader(reader);
        for (int round = 0; round < 30; round++)
        {
            NumericDocValues expected = leaf.GetNormValues("field"), norms = leaf.GetNormValues("field");
            NormsAhead ahead = norms.GetNormsAhead();
            AssertNotNull(ahead);
            int step = 1;
            for (int doc = Random().NextInt(3); doc < count; doc += Random().NextInt(step + 1))
            {
                AssertEquals("document " + doc, Norm(expected, doc), ahead.Get(doc));
                if (Random().NextInt(50) == 0)
                {
                    step = new[] { 1, 2, 5, 20, 100, 1000, 10_000 }[Random().NextInt(7)];
                }

                if (Random().NextInt(100) == 0)
                {
                    // a TermScorer changes from single scores to many at once, and back
                    var docs = new int[TestUtil.NextInt(Random(), 1, 200)];
                    int size = 0;
                    for (; size < docs.Length && doc < count; doc += 1 + Random().NextInt(step))
                    {
                        docs[size++] = doc;
                    }

                    var values = new long[size];
                    norms.LongValues(size, docs, values, 1L);
                    for (int i = 0; i < size; i++)
                    {
                        AssertEquals("document " + docs[i], Norm(expected, docs[i]), values[i]);
                    }
                }
            }
        }
    }

    private static long Norm(NumericDocValues norms, int doc)
    {
        return norms.AdvanceExact(doc) ? norms.LongValue : 1;
    }

    private sealed class AnyNorm(Random random) : ClassicSimilarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 1 + random.NextInt(255);
        }
    }
}
