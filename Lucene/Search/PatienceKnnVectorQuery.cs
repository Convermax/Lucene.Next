using Lucene.Index;
using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// <para>
/// This is a version of knn vector query that exits early when HNSW queue saturates over a <c>#saturationThreshold</c> for more than <c>#patience</c> times.
/// </para>
/// <para>
/// See <see href="https://cs.uwaterloo.ca/~jimmylin/publications/Teofili_Lin_ECIR2025.pdf">"Patience in
/// Proximity: A Simple Early Termination Strategy for HNSW Graph Traversal in Approximate k-Nearest
/// Neighbor Search"</see> (Teofili and Lin). In ECIR '25: Proceedings of the 47th European Conference
/// on Information Retrieval.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class PatienceKnnVectorQuery : AbstractKnnVectorQuery
{
    private static readonly double DEFAULT_SATURATION_THRESHOLD = 0.995D;
    private readonly int patience;
    private readonly double saturationThreshold;
    private AbstractKnnVectorQuery @delegate;
    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a float vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be wrapped</param>
    /// <param name = "saturationThreshold">the early exit saturation threshold</param>
    /// <param name = "patience">the patience parameter</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromFloatQuery(KnnFloatVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a float vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be wrapped</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromFloatQuery(KnnFloatVectorQuery knnQuery)
    {
        return new PatienceKnnVectorQuery(knnQuery, DEFAULT_SATURATION_THRESHOLD, DefaultPatience(knnQuery));
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a byte vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be wrapped</param>
    /// <param name = "saturationThreshold">the early exit saturation threshold</param>
    /// <param name = "patience">the patience parameter</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromByteQuery(KnnByteVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a byte vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromByteQuery(KnnByteVectorQuery knnQuery)
    {
        return new PatienceKnnVectorQuery(knnQuery, DEFAULT_SATURATION_THRESHOLD, DefaultPatience(knnQuery));
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for seeded vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <param name = "saturationThreshold">the early exit saturation threshold</param>
    /// <param name = "patience">the patience parameter</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromSeededQuery(SeededKnnVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for seeded vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static PatienceKnnVectorQuery FromSeededQuery(SeededKnnVectorQuery knnQuery)
    {
        return new PatienceKnnVectorQuery(knnQuery, DEFAULT_SATURATION_THRESHOLD, DefaultPatience(knnQuery));
    }

    internal PatienceKnnVectorQuery(AbstractKnnVectorQuery knnQuery, string field, int k, Query filter, KnnSearchStrategy searchStrategy, double saturationThreshold, int patience) : base(field, k, filter, searchStrategy)
    {
        this.@delegate = knnQuery;
        this.saturationThreshold = saturationThreshold;
        this.patience = patience;
    }

    public PatienceKnnVectorQuery(SeededKnnVectorQuery knnQuery, double saturationThreshold, int patience) : this(knnQuery, knnQuery.field, knnQuery.k, knnQuery.filter, knnQuery.searchStrategy, saturationThreshold, patience)
    {
    }

    public PatienceKnnVectorQuery(KnnFloatVectorQuery knnQuery, double saturationThreshold, int patience) : this(knnQuery, knnQuery.field, knnQuery.k, knnQuery.filter, knnQuery.searchStrategy, saturationThreshold, patience)
    {
    }

    public PatienceKnnVectorQuery(KnnByteVectorQuery knnQuery, double saturationThreshold, int patience) : this(knnQuery, knnQuery.field, knnQuery.k, knnQuery.filter, knnQuery.searchStrategy, saturationThreshold, patience)
    {
    }

    private static int DefaultPatience(AbstractKnnVectorQuery @delegate)
    {
        return Math.Max(7, (int)(@delegate.k * 0.3));
    }

    public override string ToString(string field)
    {
        return "PatienceKnnVectorQuery{" + "saturationThreshold=" + JavaText.Format(saturationThreshold) + ", patience=" + patience + ", delegate=" + @delegate + '}';
    }

    protected internal override IKnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new PatienceCollectorManager(@delegate.GetKnnCollectorManager(k, searcher), this);
    }

    protected internal override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
    {
        return @delegate.ApproximateSearch(context, acceptDocs, visitedLimit, knnCollectorManager);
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
        PatienceKnnVectorQuery that = (PatienceKnnVectorQuery)o;
        return saturationThreshold == that.saturationThreshold && patience == that.patience && Objects.Equals(@delegate, that.@delegate);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(base.GetHashCode(), saturationThreshold, patience, @delegate);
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

    internal override IVectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        return @delegate.CreateVectorScorer(context, fi);
    }

    internal class PatienceCollectorManager : IKnnCollectorManager
    {
        internal readonly IKnnCollectorManager knnCollectorManager;
        internal PatienceCollectorManager(IKnnCollectorManager knnCollectorManager, PatienceKnnVectorQuery pclass)
        {
            this.pclass = pclass;
            this.knnCollectorManager = knnCollectorManager;
        }

        public virtual IKnnCollector NewCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx)
        {
            return new HnswQueueSaturationCollector(knnCollectorManager.NewCollector(visitLimit, searchStrategy, ctx), this.pclass.saturationThreshold, this.pclass.patience);
        }

        public virtual IKnnCollector NewOptimisticCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx, int k)
        {
            if (knnCollectorManager.IsOptimistic())
            {
                return new HnswQueueSaturationCollector(knnCollectorManager.NewOptimisticCollector(visitLimit, searchStrategy, ctx, k), this.pclass.saturationThreshold, this.pclass.patience);
            }
            else
            {
                return null;
            }
        }

        public virtual bool IsOptimistic()
        {
            return knnCollectorManager.IsOptimistic();
        }

        private readonly PatienceKnnVectorQuery pclass;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (@delegate is SeededKnnVectorQuery seededKnnVectorQuery)
        {
            // this is required because SeededKnnVectorQuery now requires its own rewriting logic (to
            // create the seed Weight)
            @delegate = new SeededKnnVectorQuery(seededKnnVectorQuery.@delegate, seededKnnVectorQuery.seed, seededKnnVectorQuery.CreateSeedWeight(indexSearcher), @delegate.field, @delegate.k, @delegate.filter, @delegate.searchStrategy);
        }

        return base.Rewrite(indexSearcher);
    }
}
