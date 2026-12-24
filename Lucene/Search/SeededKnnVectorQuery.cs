using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// <para>
/// This is a version of knn vector query that provides a query seed to initiate the vector search.
/// NOTE: The underlying format is free to ignore the provided seed
/// </para>
/// <para>
/// See <see href="https://dl.acm.org/doi/10.1145/3539618.3591715">"Lexically-Accelerated Dense
/// Retrieval"</see> (Kulkarni, Hrishikesh and MacAvaney, Sean and Goharian, Nazli and Frieder, Ophir).
/// In SIGIR '23: Proceedings of the 46th International ACM SIGIR Conference on Research and
/// Development in Information Retrieval Pages 152 - 162
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SeededKnnVectorQuery : AbstractKnnVectorQuery
{
    internal readonly Query seed;
    internal readonly Weight seedWeight;
    internal readonly AbstractKnnVectorQuery @delegate;
    /// <summary>
    /// Construct a new SeededKnnVectorQuery instance for a float vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <param name = "seed">a query seed to initiate the vector format search</param>
    /// <returns>a new SeededKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static SeededKnnVectorQuery FromFloatQuery(KnnFloatVectorQuery knnQuery, Query seed)
    {
        return new SeededKnnVectorQuery(knnQuery, seed, null);
    }

    /// <summary>
    /// Construct a new SeededKnnVectorQuery instance for a byte vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <param name = "seed">a query seed to initiate the vector format search</param>
    /// <returns>a new SeededKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static SeededKnnVectorQuery FromByteQuery(KnnByteVectorQuery knnQuery, Query seed)
    {
        return new SeededKnnVectorQuery(knnQuery, seed, null);
    }

    internal SeededKnnVectorQuery(AbstractKnnVectorQuery knnQuery, Query seed, Weight seedWeight, string field, int k, Query filter, KnnSearchStrategy searchStrategy) : base(field, k, filter, searchStrategy)
    {
        this.@delegate = knnQuery;
        this.seed = Objects.RequireNonNull(seed);
        this.seedWeight = seedWeight;
    }

    public SeededKnnVectorQuery(KnnFloatVectorQuery knnQuery, Query seed, Weight seedWeight) : this(knnQuery, seed, seedWeight, knnQuery.field, knnQuery.k, knnQuery.filter, knnQuery.searchStrategy)
    {
    }

    public SeededKnnVectorQuery(KnnByteVectorQuery knnQuery, Query seed, Weight seedWeight) : this(knnQuery, seed, seedWeight, knnQuery.field, knnQuery.k, knnQuery.filter, knnQuery.searchStrategy)
    {
    }

    public override string ToString(string field)
    {
        return "SeededKnnVectorQuery{" + "seed=" + JavaText.Format(seed) + ", seedWeight=" + JavaText.Format(seedWeight) + ", delegate=" + JavaText.Format(@delegate) + '}';
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (seedWeight != null)
        {
            return base.Rewrite(indexSearcher);
        }

        SeededKnnVectorQuery rewritten = new SeededKnnVectorQuery(@delegate, seed, CreateSeedWeight(indexSearcher), @delegate.field, @delegate.k, @delegate.filter, @delegate.searchStrategy);
        return rewritten.Rewrite(indexSearcher);
    }

    internal virtual Weight CreateSeedWeight(IndexSearcher indexSearcher)
    {
        BooleanQuery.Builder booleanSeedQueryBuilder = new BooleanQuery.Builder().Add(seed, BooleanClause.Occur.MUST).Add(new FieldExistsQuery(field), BooleanClause.Occur.FILTER);
        if (filter != null)
        {
            booleanSeedQueryBuilder.Add(filter, BooleanClause.Occur.FILTER);
        }

        Query seedRewritten = indexSearcher.Rewrite(booleanSeedQueryBuilder.Build());
        return indexSearcher.CreateWeight(seedRewritten, ScoreMode.TOP_SCORES, 1F);
    }

    protected internal override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
    {
        return @delegate.ApproximateSearch(context, acceptDocs, visitedLimit, new SeededCollectorManager(knnCollectorManager, this));
    }

    protected internal override KnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return @delegate.GetKnnCollectorManager(k, searcher);
    }

    protected internal override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        return @delegate.ExactSearch(context, acceptIterator, queryTimeout);
    }

    protected internal override TopDocs MergeLeafResults(TopDocs[] perLeafResults)
    {
        return @delegate.MergeLeafResults(perLeafResults);
    }

    public override void Visit(QueryVisitor visitor)
    {
        @delegate.Visit(visitor);
    }

    public override bool Equals(Query o)
    {
        if (o == null || GetType() != o.GetType())
            return false;
        if (!base.Equals(o))
            return false;
        SeededKnnVectorQuery that = (SeededKnnVectorQuery)o;
        return Objects.Equals(seed, that.seed) && Objects.Equals(seedWeight, that.seedWeight) && Objects.Equals(@delegate, that.@delegate);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(base.GetHashCode(), seed, seedWeight, @delegate);
    }

    public override string GetField()
    {
        return @delegate.GetField();
    }

    public override int GetK()
    {
        return @delegate.GetK();
    }

    public override Query GetFilter()
    {
        return @delegate.GetFilter();
    }

    internal override VectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        return @delegate.CreateVectorScorer(context, fi);
    }

    internal class MappedDISI : DocIdSetIterator
    {
        internal KnnVectorValues.DocIndexIterator indexedDISI;
        internal DocIdSetIterator sourceDISI;
        internal MappedDISI(KnnVectorValues.DocIndexIterator indexedDISI, DocIdSetIterator sourceDISI)
        {
            this.indexedDISI = indexedDISI;
            this.sourceDISI = sourceDISI;
        }

        /// <summary>
        /// Advances the source iterator to the first document number that is greater than or equal to
        /// the provided target and returns the corresponding index.
        /// </summary>
        public override int Advance(int target)
        {
            int newTarget = sourceDISI.Advance(target);
            if (newTarget != NO_MORE_DOCS)
            {
                indexedDISI.Advance(newTarget);
            }

            return DocID();
        }

        public override long Cost()
        {
            return sourceDISI.Cost();
        }

        public override int DocID()
        {
            if (indexedDISI.DocID() == NO_MORE_DOCS || sourceDISI.DocID() == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }

            return indexedDISI.Index();
        }

        /// <summary>
        /// Advances to the next document in the source iterator and returns the corresponding index.
        /// </summary>
        public override int NextDoc()
        {
            int newTarget = sourceDISI.NextDoc();
            if (newTarget != NO_MORE_DOCS)
            {
                indexedDISI.Advance(newTarget);
            }

            return DocID();
        }
    }

    internal class TopDocsDISI : DocIdSetIterator
    {
        private readonly int[] sortedDocIds;
        private int idx = -1;
        internal TopDocsDISI(TopDocs topDocs, LeafReaderContext ctx)
        {
            sortedDocIds = new int[topDocs.scoreDocs.Length];
            for (int i = 0; i < topDocs.scoreDocs.Length; i++)
            {
                // Remove the doc base as added by the collector
                sortedDocIds[i] = topDocs.scoreDocs[i].doc - ctx.docBase;
            }

            Arrays.Sort(sortedDocIds);
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return sortedDocIds.Length;
        }

        public override int DocID()
        {
            if (idx == -1)
            {
                return -1;
            }
            else if (idx >= sortedDocIds.Length)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                return sortedDocIds[idx];
            }
        }

        public override int NextDoc()
        {
            idx += 1;
            return DocID();
        }
    }

    internal class SeededCollectorManager : KnnCollectorManager
    {
        internal readonly KnnCollectorManager knnCollectorManager;
        internal SeededCollectorManager(KnnCollectorManager knnCollectorManager, SeededKnnVectorQuery pclass)
        {
            this.pclass = pclass;
            this.knnCollectorManager = knnCollectorManager;
        }

        public virtual KnnCollector NewCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx)
        {
            TopScoreDocCollector seedCollector = new TopScoreDocCollectorManager(this.pclass.k, null, int.MaxValue).NewCollector();
            LeafReader leafReader = ctx.Reader();
            LeafCollector leafCollector = seedCollector.GetLeafCollector(ctx);
            if (leafCollector != null)
            {
                try
                {
                    BulkScorer lscorer = this.pclass.seedWeight.BulkScorer(ctx);
                    if (lscorer != null)
                    {
                        lscorer.Score(leafCollector, leafReader.GetLiveDocs(), 0, DocIdSetIterator.NO_MORE_DOCS);
                    }
                }
                catch (CollectionTerminatedException)
                {
                }

                leafCollector.Finish();
            }

            KnnCollector delegateCollector = knnCollectorManager.NewCollector(visitLimit, searchStrategy, ctx);
            TopDocs seedTopDocs = seedCollector.TopDocs();
            VectorScorer scorer = this.pclass.@delegate.CreateVectorScorer(ctx, leafReader.GetFieldInfos().FieldInfo(this.pclass.field));
            if (seedTopDocs.totalHits.value == 0 || scorer == null)
            {
                return delegateCollector;
            }

            DocIdSetIterator vectorIterator = scorer.GetEnumerator();
            // Handle sparse
            if (vectorIterator is IndexedDISI indexedDISI)
            {
                vectorIterator = IndexedDISI.AsDocIndexIterator(indexedDISI);
            }

            // Most underlying iterators are indexed, so we can map the seed docs to the vector docs
            if (vectorIterator is KnnVectorValues.DocIndexIterator indexIterator)
            {
                DocIdSetIterator seedDocs = new MappedDISI(indexIterator, new TopDocsDISI(seedTopDocs, ctx));
                return knnCollectorManager.NewCollector(visitLimit, new KnnSearchStrategy.Seeded(seedDocs, seedTopDocs.scoreDocs.Length, searchStrategy), ctx);
            }

            return delegateCollector;
        }

        private readonly SeededKnnVectorQuery pclass;
    }
}
