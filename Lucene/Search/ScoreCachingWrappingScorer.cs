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
public sealed class ScoreCachingWrappingScorer : Scorable
{
    private bool scoreIsCached;
    private float curScore;
    private readonly Scorable @in;
    /// <summary>
    /// Wrap the provided {@link LeafCollector} so that scores are computed lazily and cached if
    /// accessed multiple times.
    /// </summary>
    public static LeafCollector Wrap(LeafCollector collector)
    {
        if (collector is ScoreCachingWrappingLeafCollector)
        {
            return collector;
        }

        return new ScoreCachingWrappingLeafCollector(collector);
    }

    private class ScoreCachingWrappingLeafCollector : FilterLeafCollector
    {
        internal ScoreCachingWrappingLeafCollector(LeafCollector @in) : base(@in)
        {
        }

        private ScoreCachingWrappingScorer scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = new ScoreCachingWrappingScorer(scorer);
            base.SetScorer(this.scorer);
        }

        public override void Collect(int doc)
        {
            if (scorer != null)
            {
                // Invalidate cache when collecting a new doc
                scorer.scoreIsCached = false;
            }

            base.Collect(doc);
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            return @in.CompetitiveIterator();
        }
    }

    /// <summary>
    /// Creates a new instance by wrapping the given scorer.
    /// </summary>
    private ScoreCachingWrappingScorer(Scorable scorer)
    {
        this.@in = scorer;
    }

    public override float Score()
    {
        if (scoreIsCached == false)
        {
            curScore = @in.Score();
            scoreIsCached = true;
        }

        return curScore;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        @in.SetMinCompetitiveScore(minScore);
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        return Collections.Singleton(new ChildScorable(@in, "CACHED"));
    }
}