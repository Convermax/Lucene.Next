using Lucene.Index;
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
public class MultiCollector : Collector
{
    /// <summary>
    /// See {@link #wrap(Iterable)}.
    /// </summary>
    public static Collector Wrap(params Collector[] collectors)
    {
        return Wrap(DummyArrays.AsList(collectors));
    }

    /// <summary>
    /// Wraps a list of {@link Collector}s with a {@link MultiCollector}. This method works as follows:
    /// 
    /// <ul>
    ///   <li>Filters out the <code>null</code> collectors, so they are not used during search time.
    ///   <li>If the input contains 1 real collector (i.e. non-<code>null</code> ), it is returned.
    ///   <li>Otherwise the method returns a {@link MultiCollector} which wraps the non-<code>null
    ///       </code> ones.
    /// </ul>
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if either 0 collectors were input, or all collectors are
    ///     <code>null</code>.</exception>
    public static Collector Wrap(IEnumerable<Collector> collectors)
    {
        // For the user's convenience, we allow null collectors to be passed.
        // However, to improve performance, these null collectors are found
        // and dropped from the array we save for actual collection time.
        int n = 0;
        foreach (Collector c in collectors)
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
            Collector col = null;
            foreach (Collector c in collectors)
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
            Collector[] colls = new Collector[n];
            n = 0;
            foreach (Collector c in collectors)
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
    private readonly Collector[] collectors;
    private MultiCollector(params Collector[] collectors)
    {
        this.collectors = collectors;
        int numNeedsScores = 0;
        foreach (Collector collector in collectors)
        {
            if (collector.ScoreMode().NeedsScores())
            {
                numNeedsScores += 1;
            }
        }

        this.cacheScores = numNeedsScores >= 2;
    }

    public virtual ScoreMode ScoreMode()
    {
        ScoreMode? scoreMode = null;
        foreach (Collector collector in collectors)
        {
            if (scoreMode == null)
            {
                scoreMode = collector.ScoreMode();
            }
            else if (scoreMode != collector.ScoreMode())
            {
                // If score modes disagree, we don't try to be smart and just use one of the COMPLETE score
                // modes depending on whether scores are needed or not.
                if (scoreMode.Value.NeedsScores() || collector.ScoreMode().NeedsScores())
                {
                    scoreMode = Search.ScoreMode.COMPLETE;
                }
                else
                {
                    scoreMode = Search.ScoreMode.COMPLETE_NO_SCORES;
                }
            }
        }

        return scoreMode.Value;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        IList<LeafCollector> leafCollectors = new List<LeafCollector>(collectors.Length);
        ScoreMode? leafScoreMode = null;
        foreach (Collector collector in collectors)
        {
            LeafCollector leafCollector;
            try
            {
                leafCollector = collector.GetLeafCollector(context);
            }
            catch (CollectionTerminatedException _)
            {
                // this leaf collector does not need this segment
                continue;
            }

            if (leafScoreMode == null)
            {
                leafScoreMode = collector.ScoreMode();
            }
            else if (leafScoreMode != collector.ScoreMode())
            {
                leafScoreMode = Search.ScoreMode.COMPLETE;
            }

            leafCollectors.Add(leafCollector);
        }

        if (leafCollectors.IsEmpty())
        {
            throw new CollectionTerminatedException();
        }
        else
        {
            // Wraps single leaf collector that wants to skip low-scoring hits (ScoreMode.TOP_SCORES)
            // but the global score mode doesn't allow it.
            if (leafCollectors.Count == 1 && (ScoreMode() == Search.ScoreMode.TOP_SCORES || leafScoreMode != Search.ScoreMode.TOP_SCORES))
            {
                return leafCollectors[0];
            }

            LeafCollector collector = new MultiLeafCollector(leafCollectors, ScoreMode() == Search.ScoreMode.TOP_SCORES);
            if (cacheScores)
            {
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }
    }

    public virtual void SetWeight(Weight weight)
    {
        foreach (Collector collector in collectors)
        {
            collector.SetWeight(weight);
        }
    }

    /// <summary>
    /// Provides access to the wrapped {@code Collector}s for advanced use-cases
    /// </summary>
    public virtual Collector[] GetCollectors()
    {
        return collectors;
    }

    private class MultiLeafCollector : LeafCollector
    {
        private readonly LeafCollector[] collectors;
        private readonly float[] minScores;
        private readonly bool skipNonCompetitiveScores;
        internal MultiLeafCollector(IList<LeafCollector> collectors, bool skipNonCompetitive)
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
                    LeafCollector c = collectors[i];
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
                    LeafCollector c = collectors[i];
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
                    catch (CollectionTerminatedException _)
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
                LeafCollector collector = collectors[i];
                if (collector != null)
                {
                    try
                    {
                        collector.Collect(doc);
                    }
                    catch (CollectionTerminatedException _)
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
                LeafCollector collector = collectors[i];
                if (collector != null)
                {
                    try
                    {
                        collector.CollectRange(min, max);
                    }
                    catch (CollectionTerminatedException e)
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
            foreach (LeafCollector collector in collectors)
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