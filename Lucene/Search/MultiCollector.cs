using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <c>Collector</c> which allows running a search with several <c>Collector</c>s. It offers a
/// static <c>Wrap</c> method which accepts a list of collectors and wraps them with <see cref="MultiCollector"/>, while filtering out the <c>null</c> ones.
/// </para>
/// <para>
/// <b>NOTE:</b>When mixing collectors that want to skip low-scoring hits (<see cref="ScoreMode.TopScores"/>) with ones that require to see all hits, such as mixing <see cref="TopScoreDocCollector"/> and <see cref="TotalHitCountCollector"/>, it should be faster to run the query
/// twice, once for each collector, rather than using this wrapper on a single search.
/// </para>
/// </summary>
public class MultiCollector : ICollector
{
    /// <summary>
    /// See <see cref="Wrap(ICollector[])"/>.
    /// </summary>
    public static ICollector Wrap(params ICollector[] collectors)
    {
        return Wrap(Arrays.AsList(collectors));
    }

    /// <summary>
    /// Wraps a list of <c>Collector</c>s with a <see cref="MultiCollector"/>. This method works as follows:
    ///
    /// <list type="bullet">
    /// <item><description>Filters out the <c>null</c> collectors, so they are not used during search time.</description></item>
    /// <item><description>If the input contains 1 real collector (i.e. non-<c>null</c> ), it is returned.</description></item>
    /// <item><description>Otherwise the method returns a <see cref="MultiCollector"/> which wraps the non-<c>null</c> ones.</description></item>
    /// </list>
    /// </summary>
    /// <exception cref="ArgumentException">if either 0 collectors were input, or all collectors are
    ///     <c>null</c>.</exception>
    public static ICollector Wrap(IEnumerable<ICollector> collectors)
    {
        // For the user's convenience, we allow null collectors to be passed.
        // However, to improve performance, these null collectors are found
        // and dropped from the array we save for actual collection time.
        int n = 0;
        foreach (ICollector c in collectors)
        {
            if (c != null)
            {
                n++;
            }
        }

        if (n == 0)
        {
            throw new ArgumentException("At least 1 collector must not be null");
        }
        else if (n == 1)
        {
            // only 1 Collector - return it.
            ICollector col = null;
            foreach (ICollector c in collectors)
            {
                if (c != null)
                {
                    col = c;
                    break;
                }
            }

            return col;
        }
        else
        {
            ICollector[] colls = new ICollector[n];
            n = 0;
            foreach (ICollector c in collectors)
            {
                if (c != null)
                {
                    colls[n++] = c;
                }
            }

            return new MultiCollector(colls);
        }
    }

    private readonly bool cacheScores;
    private readonly ICollector[] collectors;
    private MultiCollector(params ICollector[] collectors)
    {
        this.collectors = collectors;
        int numNeedsScores = 0;
        foreach (ICollector collector in collectors)
        {
            if (collector.ScoreMode.NeedsScores())
            {
                numNeedsScores += 1;
            }
        }

        this.cacheScores = numNeedsScores >= 2;
    }

    public virtual ScoreMode ScoreMode
    {
        get
        {
            ScoreMode? scoreMode = null;
            foreach (ICollector collector in collectors)
            {
                if (scoreMode == null)
                {
                    scoreMode = collector.ScoreMode;
                }
                else if (scoreMode != collector.ScoreMode)
                {
                    // If score modes disagree, we don't try to be smart and just use one of the COMPLETE score
                    // modes depending on whether scores are needed or not.
                    if (scoreMode.Value.NeedsScores() || collector.ScoreMode.NeedsScores())
                    {
                        scoreMode = Search.ScoreMode.Complete;
                    }
                    else
                    {
                        scoreMode = Search.ScoreMode.CompleteNoScores;
                    }
                }
            }

            return scoreMode.Value;
        }
    }

    public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
    {
        IList<ILeafCollector> leafCollectors = new List<ILeafCollector>(collectors.Length);
        ScoreMode? leafScoreMode = null;
        foreach (ICollector collector in collectors)
        {
            ILeafCollector leafCollector;
            try
            {
                leafCollector = collector.GetLeafCollector(context);
            }
            catch (CollectionTerminatedException)
            {
                // this leaf collector does not need this segment
                continue;
            }

            if (leafScoreMode == null)
            {
                leafScoreMode = collector.ScoreMode;
            }
            else if (leafScoreMode != collector.ScoreMode)
            {
                leafScoreMode = Search.ScoreMode.Complete;
            }

            leafCollectors.Add(leafCollector);
        }

        if (leafCollectors.IsEmpty())
        {
            throw new CollectionTerminatedException();
        }
        else
        {
            // Wraps single leaf collector that wants to skip low-scoring hits (ScoreMode.TopScores)
            // but the global score mode doesn't allow it.
            if (leafCollectors.Count == 1 && (ScoreMode == Search.ScoreMode.TopScores || leafScoreMode != Search.ScoreMode.TopScores))
            {
                return leafCollectors[0];
            }

            ILeafCollector collector = new MultiLeafCollector(leafCollectors, ScoreMode == Search.ScoreMode.TopScores);
            if (cacheScores)
            {
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }
    }

    public virtual void SetWeight(Weight weight)
    {
        foreach (ICollector collector in collectors)
        {
            collector.SetWeight(weight);
        }
    }

    /// <summary>
    /// Provides access to the wrapped <c>Collector</c>s for advanced use-cases
    /// </summary>
    public virtual ICollector[] Collectors => collectors;

    private class MultiLeafCollector : ILeafCollector
    {
        private readonly ILeafCollector[] collectors;
        private readonly float[] minScores;
        private readonly bool skipNonCompetitiveScores;
        internal MultiLeafCollector(IList<ILeafCollector> collectors, bool skipNonCompetitive)
        {
            this.collectors = collectors.ToArray();
            this.skipNonCompetitiveScores = skipNonCompetitive;
            this.minScores = this.skipNonCompetitiveScores ? new float[this.collectors.Length] : null;
        }

        public virtual void SetScorer(Scorable scorer)
        {
            if (skipNonCompetitiveScores)
            {
                for (int i = 0; i < collectors.Length; ++i)
                {
                    ILeafCollector c = collectors[i];
                    if (c != null)
                    {
                        c.SetScorer(new MinCompetitiveScoreAwareScorable(scorer, i, minScores));
                    }
                }
            }
            else
            {
                scorer = new AnonymousFilterScorable(scorer);
                for (int i = 0; i < collectors.Length; ++i)
                {
                    ILeafCollector c = collectors[i];
                    if (c != null)
                    {
                        c.SetScorer(scorer);
                    }
                }
            }
        }

        private sealed class AnonymousFilterScorable : FilterScorable
        {
            public AnonymousFilterScorable(Scorable @in) : base(@in)
            {
            }

            public override void SetMinCompetitiveScore(float minScore)
            {
            }
        }

        public virtual void Collect(DocIdStream stream)
        {
            // A DocIdStream may only be consumed once, so give each collector its own fork. The last
            // collector consumes the original stream. All forks must be created before any collector
            // starts consuming, since forks start at the current position of the stream.
            DocIdStream[] streams = new DocIdStream[collectors.Length];
            int last = -1;
            for (int i = 0; i < collectors.Length; i++)
            {
                if (collectors[i] != null)
                {
                    if (last != -1)
                    {
                        DocIdStream fork = stream.Fork();
                        if (fork == null)
                        {
                            // This stream doesn't support forking, fall back to collecting doc by doc.
                            stream.ForEach(this.Collect);
                            return;
                        }

                        streams[last] = fork;
                    }

                    last = i;
                }
            }

            if (last == -1)
            {
                return;
            }

            streams[last] = stream;

            for (int i = 0; i < collectors.Length; i++)
            {
                DocIdStream s = streams[i];
                if (s != null)
                {
                    try
                    {
                        collectors[i].Collect(s);
                    }
                    catch (CollectionTerminatedException)
                    {
                        collectors[i].Finish();
                        collectors[i] = null;
                        if (AllCollectorsTerminated())
                        {
                            throw new CollectionTerminatedException();
                        }
                    }
                }
            }
        }

        public virtual void Collect(int doc)
        {
            for (int i = 0; i < collectors.Length; i++)
            {
                ILeafCollector collector = collectors[i];
                if (collector != null)
                {
                    try
                    {
                        collector.Collect(doc);
                    }
                    catch (CollectionTerminatedException)
                    {
                        collectors[i].Finish();
                        collectors[i] = null;
                        if (AllCollectorsTerminated())
                        {
                            throw new CollectionTerminatedException();
                        }
                    }
                }
            }
        }

        public virtual void CollectRange(int min, int max)
        {
            for (int i = 0; i < collectors.Length; i++)
            {
                ILeafCollector collector = collectors[i];
                if (collector != null)
                {
                    try
                    {
                        collector.CollectRange(min, max);
                    }
                    catch (CollectionTerminatedException)
                    {
                        collectors[i].Finish();
                        collectors[i] = null;
                        if (AllCollectorsTerminated())
                        {
                            throw new CollectionTerminatedException();
                        }
                    }
                }
            }
        }

        public virtual void Finish()
        {
            foreach (ILeafCollector collector in collectors)
            {
                if (collector != null)
                {
                    collector.Finish();
                }
            }
        }

        private bool AllCollectorsTerminated()
        {
            for (int i = 0; i < collectors.Length; i++)
            {
                if (collectors[i] != null)
                {
                    return false;
                }
            }

            return true;
        }
    }

    internal sealed class MinCompetitiveScoreAwareScorable : FilterScorable
    {
        private readonly int idx;
        private readonly float[] minScores;
        internal MinCompetitiveScoreAwareScorable(Scorable @in, int idx, float[] minScores) : base(@in)
        {
            this.idx = idx;
            this.minScores = minScores;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            if (minScore > minScores[idx])
            {
                minScores[idx] = minScore;
                @in.SetMinCompetitiveScore(MinScore());
            }
        }

        private float MinScore()
        {
            float min = float.MaxValue;
            for (int i = 0; i < minScores.Length; i++)
            {
                if (minScores[i] < min)
                {
                    min = minScores[i];
                }
            }

            return min;
        }
    }
}
