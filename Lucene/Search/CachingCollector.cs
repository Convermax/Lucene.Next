using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Caches all docs, and optionally also scores, coming from a search, and is then able to replay
/// them to another collector. You specify the max RAM this class may use. Once the collection is
/// done, call <c>IsCached</c>. If this returns true, you can use <c>Replay(Collector)</c>
/// against a new collector. If it returns false, this means too much RAM was required and you must
/// instead re-run the original search.
/// </para>
/// <para>
/// <b>NOTE</b>: this class consumes 4 (or 8 bytes, if scoring is cached) per collected document.
/// If the result set is large this can easily be a very substantial amount of RAM!
/// </para>
/// <para>
/// See the Lucene <c>modules/grouping</c> module for more details including a full code
/// example.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class CachingCollector : FilterCollector
{
    private static readonly int INITIAL_ARRAY_SIZE = 128;
    private sealed class CachedScorable : Scorable
    {
        // NOTE: these members are package-private b/c that way accessing them from
        // the outer class does not incur access check by the JVM. The same
        // situation would be if they were defined in the outer class as private
        // members.
        internal float score;
        public override float Score()
        {
            return score;
        }
    }

    private class NoScoreCachingCollector : CachingCollector
    {
        internal IList<LeafReaderContext> contexts;
        internal IList<int[]> docs;
        internal int maxDocsToCache;
        internal NoScoreCachingCollector(ICollector @in, int maxDocsToCache) : base(@in)
        {
            this.maxDocsToCache = maxDocsToCache;
            contexts = new List<LeafReaderContext>();
            docs = new List<int[]>();
        }

        protected virtual NoScoreCachingLeafCollector Wrap(ILeafCollector @in, int maxDocsToCache)
        {
            return new NoScoreCachingLeafCollector(@in, maxDocsToCache, this);
        }

        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            ILeafCollector @in = this.@in.GetLeafCollector(context);
            if (maxDocsToCache >= 0)
            {
                if (contexts != null)
                {
                    contexts.Add(context);
                }

                return Wrap(@in, maxDocsToCache);
            }
            else
            {
                return @in;
            }
        }

        internal virtual void Invalidate()
        {
            maxDocsToCache = -1;
            contexts = null;
            this.docs = null;
        }

        protected virtual void Collect(ILeafCollector collector, int i)
        {
            int[] docs = this.docs[i];
            foreach (int doc in docs)
            {
                collector.Collect(doc);
            }

            collector.Finish();
        }

        public override void Replay(ICollector other)
        {
            if (!IsCached())
            {
                throw new InvalidOperationException("cannot replay: cache was cleared because too much RAM was required");
            }

            if (Asserts.Enabled && !(docs.Count == contexts.Count))
                throw new InvalidOperationException("docs.Count==contexts.Count");
            for (int i = 0; i < contexts.Count; ++i)
            {
                LeafReaderContext context = contexts[i];
                ILeafCollector collector = other.GetLeafCollector(context);
                Collect(collector, i);
            }
        }
    }

    private class ScoreCachingCollector : NoScoreCachingCollector
    {
        internal IList<float[]> scores;
        internal ScoreCachingCollector(ICollector @in, int maxDocsToCache) : base(@in, maxDocsToCache)
        {
            scores = new List<float[]>();
        }

        protected override NoScoreCachingLeafCollector Wrap(ILeafCollector @in, int maxDocsToCache)
        {
            return new ScoreCachingLeafCollector(@in, maxDocsToCache, this);
        }

        /// <summary>
        /// Ensure the scores are collected so they can be replayed, even if the wrapped collector
        /// doesn't need them.
        /// </summary>
        public override ScoreMode ScoreMode()
        {
            return Search.ScoreMode.COMPLETE;
        }

        protected override void Collect(ILeafCollector collector, int i)
        {
            int[] docs = this.docs[i];
            float[] scores = this.scores[i];
            if (Asserts.Enabled && !(docs.Length == scores.Length))
                throw new InvalidOperationException("docs.length==scores.length");
            CachedScorable scorer = new CachedScorable();
            collector.SetScorer(scorer);
            for (int j = 0; j < docs.Length; ++j)
            {
                scorer.score = scores[j];
                collector.Collect(docs[j]);
            }
        }
    }

    private class NoScoreCachingLeafCollector : FilterLeafCollector
    {
        internal readonly int maxDocsToCache;
        internal readonly NoScoreCachingCollector collector;
        internal int[] docs;
        internal int docCount;
        internal NoScoreCachingLeafCollector(ILeafCollector @in, int maxDocsToCache, NoScoreCachingCollector collector) : base(@in)
        {
            this.pclass = collector;
            this.maxDocsToCache = maxDocsToCache;
            this.collector = collector;
            docs = new int[Math.Min(maxDocsToCache, INITIAL_ARRAY_SIZE)];
            docCount = 0;
        }

        protected virtual void Grow(int newLen)
        {
            docs = ArrayUtil.GrowExact(docs, newLen);
        }

        protected virtual void Invalidate()
        {
            docs = null;
            docCount = -1;
            this.pclass.cached = false;
        }

        protected virtual void Buffer(int doc)
        {
            docs[docCount] = doc;
        }

        public override void Collect(int doc)
        {
            if (docs != null)
            {
                if (docCount >= docs.Length)
                {
                    if (docCount >= maxDocsToCache)
                    {
                        Invalidate();
                    }
                    else
                    {
                        int newLen = Math.Min(ArrayUtil.Oversize(docCount + 1, sizeof(int)), maxDocsToCache);
                        Grow(newLen);
                    }
                }

                if (docs != null)
                {
                    Buffer(doc);
                    ++docCount;
                }
            }

            base.Collect(doc);
        }

        protected virtual void PostCollect()
        {
            int[] docs = CachedDocs();
            collector.maxDocsToCache -= docs.Length;
            collector.docs.Add(docs);
        }

        public override void Finish()
        {
            if (!HasCache())
            {
                collector.Invalidate();
            }
            else
            {
                PostCollect();
            }
        }

        internal virtual bool HasCache()
        {
            return docs != null;
        }

        internal virtual int[] CachedDocs()
        {
            return docs == null ? null : ArrayUtil.CopyOfSubArray(docs, 0, docCount);
        }

        private readonly CachingCollector pclass;
    }

    private class ScoreCachingLeafCollector : NoScoreCachingLeafCollector
    {
        internal Scorable scorer;
        internal float[] scores;
        internal ScoreCachingLeafCollector(ILeafCollector @in, int maxDocsToCache, ScoreCachingCollector collector) : base(@in, maxDocsToCache, collector)
        {
            scores = new float[docs.Length];
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            base.SetScorer(scorer);
        }

        protected override void Grow(int newLen)
        {
            base.Grow(newLen);
            scores = ArrayUtil.GrowExact(scores, newLen);
        }

        protected override void Invalidate()
        {
            base.Invalidate();
            scores = null;
        }

        protected override void Buffer(int doc)
        {
            base.Buffer(doc);
            scores[docCount] = scorer.Score();
        }

        internal virtual float[] CachedScores()
        {
            return docs == null ? null : ArrayUtil.CopyOfSubArray(scores, 0, docCount);
        }

        protected override void PostCollect()
        {
            base.PostCollect();
            ((ScoreCachingCollector)collector).scores.Add(CachedScores());
        }
    }

    /// <summary>
    /// Creates a <see cref="Lucene.Search.CachingCollector"/> which does not wrap another collector. The cached documents
    /// and scores can later be <see cref="Replay(ICollector)">replayed</see>.
    /// </summary>
    public static CachingCollector Create(bool cacheScores, double maxRAMMB)
    {
        ICollector other = new AnonymousSimpleCollector();
        return Create(other, cacheScores, maxRAMMB);
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        public override void Collect(int doc)
        {
        }

        public override ScoreMode ScoreMode()
        {
            return Search.ScoreMode.COMPLETE;
        }
    }

    /// <summary>
    /// Create a new <see cref="Lucene.Search.CachingCollector"/> that wraps the given collector and caches documents and
    /// scores up to the specified RAM threshold.
    /// </summary>
    /// <param name="other">the Collector to wrap and delegate calls to.</param>
    /// <param name="cacheScores">whether to cache scores in addition to document IDs. Note that this
    ///     increases the RAM consumed per doc</param>
    /// <param name="maxRAMMB">the maximum RAM in MB to consume for caching the documents and scores. If the
    ///     collector exceeds the threshold, no documents and scores are cached.</param>
    public static CachingCollector Create(ICollector other, bool cacheScores, double maxRAMMB)
    {
        int bytesPerDoc = sizeof(int);
        if (cacheScores)
        {
            bytesPerDoc += sizeof(float);
        }

        int maxDocsToCache = (int)((maxRAMMB * 1024 * 1024) / bytesPerDoc);
        return Create(other, cacheScores, maxDocsToCache);
    }

    /// <summary>
    /// Create a new <see cref="Lucene.Search.CachingCollector"/> that wraps the given collector and caches documents and
    /// scores up to the specified max docs threshold.
    /// </summary>
    /// <param name="other">the Collector to wrap and delegate calls to.</param>
    /// <param name="cacheScores">whether to cache scores in addition to document IDs. Note that this
    ///     increases the RAM consumed per doc</param>
    /// <param name="maxDocsToCache">the maximum number of documents for caching the documents and possible
    ///     the scores. If the collector exceeds the threshold, no documents and scores are cached.</param>
    public static CachingCollector Create(ICollector other, bool cacheScores, int maxDocsToCache)
    {
        return cacheScores ? new ScoreCachingCollector(other, maxDocsToCache) : new NoScoreCachingCollector(other, maxDocsToCache);
    }

    // visible for other threads in concurrent search mode
    internal volatile bool cached;
    private CachingCollector(ICollector @in) : base(@in)
    {
        cached = true;
    }

    /// <summary>
    /// Return true is this collector is able to replay collection.
    /// </summary>
    public bool IsCached()
    {
        return cached;
    }

    /// <summary>
    /// Replays the cached doc IDs (and scores) to the given Collector. If this instance does not cache
    /// scores, then Scorer is not set on <c>other.setScorer</c> as well as scores are not replayed.
    /// </summary>
    /// <exception cref="InvalidOperationException">if this collector is not cached (i.e., if the RAM limits were too
    ///     low for the number of documents + scores to cache).</exception>
    /// <exception cref="ArgumentException">if the given Collect's does not support out-of-order
    ///     collection, while the collector passed to the ctor does.</exception>
    public abstract void Replay(ICollector other);
}
