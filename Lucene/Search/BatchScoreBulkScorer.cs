using System.Numerics;
using System.Runtime.Intrinsics;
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
        if (collector.GetCompetitiveIterator() != null)
        {
            return new Weight.DefaultBulkScorer(scorer).Score(collector, acceptDocs, min, max);
        }

        collector.SetScorer(scorable);
        scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
        if (scorer.DocID < min)
        {
            scorer.GetIterator().Advance(min);
        }

        for (scorer.NextDocsAndScores(max, acceptDocs, buffer); buffer.Size > 0; scorer.NextDocsAndScores(max, acceptDocs, buffer))
        {
            Collect(collector, scorable, buffer);
            scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
        }

        return scorer.DocID;
    }

    internal static void Collect(ILeafCollector collector, SimpleScorable scorable, DocAndFloatFeatureBuffer buffer)
    {
        for (int i = 0, size = buffer.Size; i < size; i++)
        {
            // most cannot get among the best any more
            if (Vector256.IsHardwareAccelerated && i <= size - Vector256<float>.Count)
            {
                uint competitive = Vector256.GreaterThanOrEqual(Vector256.Create(buffer.Features, i), Vector256.Create(scorable.minCompetitiveScore)).ExtractMostSignificantBits();
                if (competitive == 0)
                {
                    i += Vector256<float>.Count - 1;
                    continue;
                }

                i += BitOperations.TrailingZeroCount(competitive);
            }

            float score = scorable.score = buffer.Features[i];
            if (score >= scorable.minCompetitiveScore)
            {
                collector.Collect(buffer.Docs[i]);
            }
        }
    }

    public override long Cost => scorer.GetIterator().Cost;
}
