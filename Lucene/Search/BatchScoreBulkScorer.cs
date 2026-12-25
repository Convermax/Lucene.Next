using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A bulk scorer used when <c>ScoreMode.NeedsScores()</c> is true and <see cref="Scorer.NextDocsAndScores"/> has optimizations to run faster than one-by-one iteration.
/// </summary>
internal class BatchScoreBulkScorer : BulkScorer
{
    private readonly SimpleScorable scorable = new SimpleScorable();
    private readonly DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
    private readonly Scorer scorer;
    internal BatchScoreBulkScorer(Scorer scorer)
    {
        this.scorer = scorer;
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        if (collector.CompetitiveIterator() != null)
        {
            return new Weight.DefaultBulkScorer(scorer).Score(collector, acceptDocs, min, max);
        }

        collector.SetScorer(scorable);
        scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
        if (scorer.DocID() < min)
        {
            scorer.GetEnumerator().Advance(min);
        }

        for (scorer.NextDocsAndScores(max, acceptDocs, buffer); buffer.size > 0; scorer.NextDocsAndScores(max, acceptDocs, buffer))
        {
            for (int i = 0, size = buffer.size; i < size; i++)
            {
                float score = scorable.score = buffer.features[i];
                if (score >= scorable.minCompetitiveScore)
                {
                    collector.Collect(buffer.docs[i]);
                }
            }

            scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
        }

        return scorer.DocID();
    }

    public override long Cost()
    {
        return scorer.GetEnumerator().Cost();
    }
}
