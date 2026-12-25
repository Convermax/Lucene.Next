using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search;

public class TestScorerUtil : LuceneTestCase
{
    public virtual void TestLikelyFixedBits()
    {
        AssertNull(ScorerUtil.LikelyLiveDocs(null));
        IBits bits1 = new SparseFixedBitSet(10);
        AssertNotSame(bits1, ScorerUtil.LikelyLiveDocs(bits1));
        IBits bits2 = new IBits.MatchAllBits(10);
        AssertNotSame(bits2, ScorerUtil.LikelyLiveDocs(bits2));
        AssertEquals(ScorerUtil.LikelyLiveDocs(bits1).GetType(), ScorerUtil.LikelyLiveDocs(bits2).GetType());
        using (Directory dir = new ByteBuffersDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec()).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Document doc = new Document();
            doc.Add(new StringField("id", "1", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Document();
            doc.Add(new StringField("id", "2", Field.Store.NO));
            w.AddDocument(doc);
            w.DeleteDocuments(new Term("id", "1"));
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader leafReader = reader.Leaves()[0].Reader();
                IBits acceptDocs = leafReader.GetLiveDocs();
                AssertNotNull(acceptDocs);
                AssertSame(acceptDocs, ScorerUtil.LikelyLiveDocs(acceptDocs));
            }
        }
    }

    public virtual void TestLikelyImpactsEnum()
    {
        DocIdSetIterator iterator = DocIdSetIterator.All(10);
        AssertTrue(ScorerUtil.LikelyImpactsEnum(iterator) is FilterDocIdSetIterator);
        using (Directory dir = new ByteBuffersDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec())))
        {
            Document doc = new Document();
            doc.Add(new FeatureField("field", "value", 1F));
            w.AddDocument(doc);
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader leafReader = reader.Leaves()[0].Reader();
                TermsEnum te = leafReader.Terms("field").GetEnumerator();
                AssertTrue(te.SeekExact(new BytesRef("value")));
                ImpactsEnum ie = te.Impacts(PostingsEnum.FREQS);
                AssertSame(ie, ScorerUtil.LikelyImpactsEnum(ie));
            }
        }
    }

    public virtual void TestMinRequiredScore()
    {
        int iters = AtLeast(10000);
        for (int iter = 0; iter < iters; iter++)
        {
            double maxRemainingScore = Random().NextDouble();
            float minCompetitiveScore = Random().NextFloat();
            int numScorers = Random().NextInt(1, 1000);
            double minRequiredScore = ScorerUtil.MinRequiredScore(maxRemainingScore, minCompetitiveScore, numScorers);
            if (minCompetitiveScore < maxRemainingScore)
            {
                AssertTrue(minRequiredScore <= 0);
            }
            else
            {
                // The value before minRequiredScore must not be able to produce a score >=
                // minCompetitiveScore.
                AssertThat((float)MathUtil.SumUpperBound(MathUtils.NextDown(minRequiredScore) + maxRemainingScore, numScorers), LessThan(minCompetitiveScore));
            }

            // NOTE: we need to assert the internal while loop ends within an acceptable iterations. But
            // it seems there is no easy way to do this assertion, so the assertion below relies on the
            // internal implementation detail of ScorerUtil.minRequiredScore
            double initialMinRequiredScore = minCompetitiveScore - maxRemainingScore;
            double subtraction = MathUtils.Ulp(minCompetitiveScore);
            int expectConverge = 10;
            for (int i = 0; i < expectConverge; i++)
            {
                initialMinRequiredScore -= subtraction;
            }

            AssertTrue(initialMinRequiredScore <= minRequiredScore);
        }
    }
}
