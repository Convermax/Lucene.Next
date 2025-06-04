using Lucene.Util;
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

namespace Lucene.Search;
internal class BatchScoreBulkScorer : BulkScorer
{
    private readonly SimpleScorable scorable = new SimpleScorable();
    private readonly DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
    private readonly Scorer scorer;
    internal BatchScoreBulkScorer(Scorer scorer)
    {
        this.scorer = scorer;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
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