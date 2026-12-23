using Lucene.Index;
using Lucene.Search.Knn;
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
    /// <remarks>@lucene.experimental</remarks>
    public static PatienceKnnVectorQuery FromFloatQuery(KnnFloatVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a float vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be wrapped</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>@lucene.experimental</remarks>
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
    /// <remarks>@lucene.experimental</remarks>
    public static PatienceKnnVectorQuery FromByteQuery(KnnByteVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for a byte vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>@lucene.experimental</remarks>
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
    /// <remarks>@lucene.experimental</remarks>
    public static PatienceKnnVectorQuery FromSeededQuery(SeededKnnVectorQuery knnQuery, double saturationThreshold, int patience)
    {
        return new PatienceKnnVectorQuery(knnQuery, saturationThreshold, patience);
    }

    /// <summary>
    /// Construct a new PatienceKnnVectorQuery instance for seeded vector field
    /// </summary>
    /// <param name = "knnQuery">the knn query to be seeded</param>
    /// <returns>a new PatienceKnnVectorQuery instance</returns>
    /// <remarks>@lucene.experimental</remarks>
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
        return Math.Max(7, (int)((@delegate.k * 0.3)));
    }

    public override string ToString(string field)
    {
        return "PatienceKnnVectorQuery{" + "saturationThreshold=" + JavaText.Format(saturationThreshold) + ", patience=" + patience + ", delegate=" + @delegate + '}';
    }

    public override KnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new PatienceCollectorManager(@delegate.GetKnnCollectorManager(k, searcher), this);
    }

    public override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
    {
        return @delegate.ApproximateSearch(context, acceptDocs, visitedLimit, knnCollectorManager);
    }

    public override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        return @delegate.ExactSearch(context, acceptIterator, queryTimeout);
    }

    public override TopDocs MergeLeafResults(TopDocs[] perLeafResults)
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
        PatienceKnnVectorQuery that = (PatienceKnnVectorQuery)(o);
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

    internal override VectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        return @delegate.CreateVectorScorer(context, fi);
    }

    internal class PatienceCollectorManager : KnnCollectorManager
    {
        internal readonly KnnCollectorManager knnCollectorManager;
        internal PatienceCollectorManager(KnnCollectorManager knnCollectorManager, PatienceKnnVectorQuery pclass)
        {
            this.pclass = pclass;
            this.knnCollectorManager = knnCollectorManager;
        }

        public virtual KnnCollector NewCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx)
        {
            return new HnswQueueSaturationCollector(knnCollectorManager.NewCollector(visitLimit, searchStrategy, ctx), this.pclass.saturationThreshold, this.pclass.patience);
        }

        public virtual KnnCollector NewOptimisticCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx, int k)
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