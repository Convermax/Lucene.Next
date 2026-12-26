using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// Base class for grouping related tests.
/// </summary>
// TODO (MvG) : The grouping tests contain a lot of code duplication. Try to move the common code to
// this class..
public abstract class AbstractGroupingTestCase : LuceneTestCase
{
    protected virtual string GenerateRandomNonEmptyString()
    {
        string randomValue;
        do
        {
            // B/c of DV based impl we can't see the difference between an empty string and a null value.
            // For that reason we don't generate empty string
            // groups.
            randomValue = TestUtil.RandomRealisticUnicodeString(Random());
            // randomValue = _TestUtil.randomSimpleString(random());
        }
        while (randomValue.IsEmpty());
        return randomValue;
    }

    protected static void AssertScoreDocsEquals(ScoreDoc[] expected, ScoreDoc[] actual)
    {
        AssertEquals(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(expected[i].Doc, actual[i].Doc);
            AssertEquals(expected[i].Score, actual[i].Score, 0);
        }
    }

    protected internal class Shard : IDisposable
    {
        internal readonly Directory directory;
        internal readonly RandomIndexWriter writer;
        internal IndexSearcher searcher;

        internal Shard()
        {
            this.directory = NewDirectory();
            IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
            config.MergePolicy = NewLogMergePolicy();
            this.writer = new RandomIndexWriter(Random(), directory, config);
        }

        internal virtual IndexSearcher IndexSearcher
        {
            get
            {
                if (searcher == null)
                { // BlockGroupingCollectorManager does not support INTRA_SEGMENT concurrency (requires more // work).
                    searcher = NewSearcher(writer.GetReader(), Random().NextBoolean(), Random().NextBoolean(), Concurrency.InterSegment);
                }

                return searcher;
            }
        }

        public virtual void Dispose()
        {
            if (searcher != null)
            {
                searcher.IndexReader.Dispose();
            }

            IOUtils.Dispose(writer, directory);
        }
    }
}
