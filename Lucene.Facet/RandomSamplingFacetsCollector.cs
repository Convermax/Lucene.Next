using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using DimConfig = Lucene.Facet.FacetsConfig.DimConfig;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Collects hits for subsequent faceting, using sampling if needed. Once you've run a search and
/// collect hits into this, instantiate one of the <see cref="Facets"/> subclasses to do the facet
/// counting. Note that this collector does not collect the scores of matching docs (i.e. <see cref="FacetsCollector.MatchingDocs.Scores"/>) is <c>null</c>.
/// </para>
/// <para>
/// If you require the original set of hits, you can call <see cref="GetOriginalMatchingDocs"/>.
/// Also, since the counts of the top-facets is based on the sampled set, you can amortize the counts
/// by calling <see cref="AmortizeFacetCounts"/>.
/// </para>
/// </summary>
public class RandomSamplingFacetsCollector : FacetsCollector
{
    /// <summary>
    /// <para>
    /// Faster alternative for java.util.Random, inspired by
    /// http://dmurphy747.wordpress.com/2011/03/23/xorshift-vs-random- performance-in-java/
    /// </para>
    /// <para>
    /// Has a period of 2^64-1
    /// </para>
    /// </summary>
    private class XORShift64Random
    {
        private long x;

        /// <summary>
        /// Creates a xorshift random generator using the provided seed
        /// </summary>
        public XORShift64Random(long seed)
        {
            x = seed == 0 ? unchecked((int)0xdeadbeef) : seed;
        }

        /// <summary>
        /// Get the next random long value
        /// </summary>
        public virtual long RandomLong()
        {
            x ^= (x << 21);
            x ^= (x >>> 35);
            x ^= (x << 4);
            return x;
        }

        /// <summary>
        /// Get the next random int, between 0 (inclusive) and n (exclusive)
        /// </summary>
        public virtual int NextInt(int n)
        {
            int res = (int)(RandomLong() % n);
            return (res < 0) ? -res : res;
        }
    }

    private static readonly int NotCalculated = -1;

    private readonly int sampleSize;
    private readonly XORShift64Random random;

    private double samplingRate;
    private IList<MatchingDocs> sampledDocs;
    private int totalHits = NotCalculated;
    private int leftoverBin = NotCalculated;
    private int leftoverIndex = NotCalculated;

    /// <summary>
    /// Constructor with the given sample size and default seed.
    /// </summary>
    /// <seealso cref="RandomSamplingFacetsCollector(int, long)"/>
    public RandomSamplingFacetsCollector(int sampleSize) : this(sampleSize, 0)
    {
    }

    /// <summary>
    /// Constructor with the given sample size and seed.
    /// </summary>
    /// <param name="sampleSize">The preferred sample size. If the number of hits is greater than the size,
    ///     sampling will be done using a sample ratio of sampling size / totalN. For example: 1000
    ///     hits, sample size = 10 results in samplingRatio of 0.01. If the number of hits is lower, no
    ///     sampling is done at all</param>
    /// <param name="seed">The random seed. If <c>0</c> then a seed will be chosen for you.</param>
    public RandomSamplingFacetsCollector(int sampleSize, long seed) : base(false)
    {
        this.sampleSize = sampleSize;
        this.random = new XORShift64Random(seed);
        this.sampledDocs = null;
    }

    /// <summary>
    /// <para>
    /// Returns the sampled list of the matching documents. Note that a <see cref="FacetsCollector.MatchingDocs"/> instance is returned per segment, even if no hits from that
    /// segment are included in the sampled set.
    /// </para>
    /// <para>
    /// Note: One or more of the MatchingDocs might be empty (not containing any hits) as result of
    /// sampling.
    /// </para>
    /// <para>
    /// Note: <c>MatchingDocs.totalHits</c> is copied from the original MatchingDocs, scores is set
    /// to <c>null</c>
    /// </para>
    /// </summary>
    public override IList<MatchingDocs> GetMatchingDocs()
    {
        IList<MatchingDocs> matchingDocs = base.GetMatchingDocs();
        if (totalHits == NotCalculated)
        {
            totalHits = 0;
            foreach (MatchingDocs md in matchingDocs)
            {
                totalHits += md.TotalHits;
            }
        }

        if (totalHits <= sampleSize)
        {
            return matchingDocs;
        }

        if (sampledDocs == null)
        {
            samplingRate = (1.0 * sampleSize) / totalHits;
            sampledDocs = CreateSampledDocs(matchingDocs);
        }

        return sampledDocs;
    }

    /// <summary>
    /// Returns the original matching documents.
    /// </summary>
    public virtual IList<MatchingDocs> GetOriginalMatchingDocs() => base.GetMatchingDocs();

    /// <summary>
    /// Create a sampled copy of the matching documents list.
    /// </summary>
    private IList<MatchingDocs> CreateSampledDocs(IList<MatchingDocs> matchingDocsList)
    {
        IList<MatchingDocs> sampledDocsList = new List<MatchingDocs>(matchingDocsList.Count);
        foreach (MatchingDocs docs in matchingDocsList)
        {
            sampledDocsList.Add(CreateSample(docs));
        }

        return sampledDocsList;
    }

    /// <summary>
    /// Create a sampled of the given hits.
    /// </summary>
    private MatchingDocs CreateSample(MatchingDocs docs)
    {
        int maxdoc = docs.Context.Reader.MaxDoc;

        // TODO: we could try the WAH8DocIdSet here as well, as the results will be sparse
        FixedBitSet sampleDocs = new FixedBitSet(maxdoc);

        int binSize = (int)(1.0 / samplingRate);

        try
        {
            int counter = 0;
            int limit, randomIndex;
            if (leftoverBin != NotCalculated)
            {
                limit = leftoverBin;
                // either NOT_CALCULATED, which means we already sampled from that bin,
                // or the next document to sample
                randomIndex = leftoverIndex;
            }
            else
            {
                limit = binSize;
                randomIndex = random.NextInt(binSize);
            }

            DocIdSetIterator it = docs.Bits.GetIterator();
            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
            {
                if (counter == randomIndex)
                {
                    sampleDocs.Set(doc);
                }

                counter++;
                if (counter >= limit)
                {
                    counter = 0;
                    limit = binSize;
                    randomIndex = random.NextInt(binSize);
                }
            }

            if (counter == 0)
            {
                // we either exhausted the bin and the iterator at the same time, or
                // this segment had no results. in the latter case we might want to
                // carry leftover to the next segment as is, but that complicates the
                // code and doesn't seem so important.
                leftoverBin = leftoverIndex = NotCalculated;
            }
            else
            {
                leftoverBin = limit - counter;
                if (randomIndex > counter)
                {
                    // the document to sample is in the next bin
                    leftoverIndex = randomIndex - counter;
                }
                else if (randomIndex < counter)
                {
                    // we sampled a document from the bin, so just skip over remaining
                    // documents in the bin in the next segment.
                    leftoverIndex = NotCalculated;
                }
            }

            return new MatchingDocs(docs.Context, new BitDocIdSet(sampleDocs), docs.TotalHits, null);
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Note: if you use a counting <see cref="Facets"/> implementation, you can amortize the sampled counts
    /// by calling this method. Uses the <see cref="FacetsConfig"/> and the <see cref="IndexSearcher"/> to
    /// determine the upper bound for each facet value.
    /// </summary>
    public virtual FacetResult AmortizeFacetCounts(FacetResult res, FacetsConfig config, IndexSearcher searcher)
    {
        if (res == null || totalHits <= sampleSize)
        {
            return res;
        }

        LabelAndValue[] fixedLabelValues = new LabelAndValue[res.LabelValues.Length];
        IndexReader reader = searcher.IndexReader;
        DimConfig dimConfig = config.GetDimConfig(res.Dim);

        // +2 to prepend dimension, append child label
        string[] childPath = new string[res.Path.Length + 2];
        childPath[0] = res.Dim;

        Array.Copy(res.Path, 0, childPath, 1, res.Path.Length); // reuse

        for (int i = 0; i < res.LabelValues.Length; i++)
        {
            childPath[res.Path.Length + 1] = res.LabelValues[i].Label;
            string fullPath = FacetsConfig.PathToString(childPath, childPath.Length);
            int max = reader.GetDocFreq(new Term(dimConfig.IndexFieldName, fullPath));
            int correctedCount = (int)(res.LabelValues[i].Value.DoubleValue / samplingRate);
            correctedCount = Math.Min(max, correctedCount);
            fixedLabelValues[i] = new LabelAndValue(res.LabelValues[i].Label, correctedCount);
        }

        // cap the total count on the total number of non-deleted documents in the reader
        int correctedTotalCount = res.Value.IntValue;
        if (correctedTotalCount > 0)
        {
            correctedTotalCount = Math.Min(reader.NumDocs, (int)(res.Value.DoubleValue / samplingRate));
        }

        return new FacetResult(res.Dim, res.Path, correctedTotalCount, fixedLabelValues, res.ChildCount);
    }

    /// <summary>
    /// Returns the sampling rate that was used.
    /// </summary>
    public virtual double SamplingRate => samplingRate;

    /// <summary>
    /// Creates a <see cref="ICollectorManager{C, T}"/> for concurrent random sampling through <see cref="RandomSamplingFacetsCollector"/>
    /// </summary>
    public static ICollectorManager<RandomSamplingFacetsCollector, RandomSamplingFacetsCollector> CreateManager(int sampleSize, long seed)
    {
        return new AnonymousCollectorManager(sampleSize, seed);
    }

    private sealed class AnonymousCollectorManager(int sampleSize, long seed) : ICollectorManager<RandomSamplingFacetsCollector, RandomSamplingFacetsCollector>
    {
        public RandomSamplingFacetsCollector NewCollector()
        {
            return new RandomSamplingFacetsCollector(sampleSize, seed);
        }

        public RandomSamplingFacetsCollector Reduce(ICollection<RandomSamplingFacetsCollector> collectors)
        {
            if (collectors == null || collectors.Count == 0)
            {
                return new RandomSamplingFacetsCollector(sampleSize, seed);
            }

            if (collectors.Count == 1)
            {
                return collectors.First();
            }

            return new ReducedRandomSamplingFacetsCollector(sampleSize, seed, collectors);
        }
    }

    private class ReducedRandomSamplingFacetsCollector : RandomSamplingFacetsCollector
    {
        internal ReducedRandomSamplingFacetsCollector(int sampleSize, long seed, ICollection<RandomSamplingFacetsCollector> facetsCollectors) : base(sampleSize, seed)
        {
            this.GetOriginalMatchingDocs().AddAll(FacetsCollectorManager.ReduceMatchingDocs(facetsCollectors.Cast<FacetsCollector>().ToList()));
        }
    }
}
