using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search.Knn;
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
using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;

namespace Lucene.Search;
/// <summary>
/// Uses {@link KnnVectorsReader#search(String, short[], KnnCollector, AcceptDocs)} to perform
/// nearest neighbour search.
///
/// <p>This query also allows for performing a kNN search subject to a filter. In this case, it first
/// executes the filter for each leaf, then chooses a strategy dynamically:
///
/// <ul>
///   <li>If the filter cost is less than k, just execute an exact search
///   <li>Otherwise run a kNN search subject to the filter
///   <li>If the kNN search visits too many vectors without completing, stop and run an exact search
/// </ul>
/// </summary>
public class KnnFloat16VectorQuery : AbstractKnnVectorQuery
{
    private static readonly TopDocs NO_RESULTS = TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;

    protected readonly short[] target;

    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloat16VectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <exception cref = "IllegalArgumentException">if <code>k</code> is less than 1</exception>
    public KnnFloat16VectorQuery(string field, short[] target, int k) : this(field, target, k, null)
    {
    }

    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloat16VectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <param name = "filter">a filter applied before the vector search</param>
    /// <exception cref = "IllegalArgumentException">if <code>k</code> is less than 1</exception>
    public KnnFloat16VectorQuery(string field, short[] target, int k, Query filter) : this(field, target, k, filter, DEFAULT)
    {
    }

    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloat16VectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <param name = "filter">a filter applied before the vector search</param>
    /// <param name = "searchStrategy">the search strategy to use. If null, the default strategy will be used.
    /// The underlying format may not support all strategies and is free to ignore the requested
    /// strategy.</param>
    /// <remarks>@lucene.experimental</remarks>
    public KnnFloat16VectorQuery(string field, short[] target, int k, Query filter, KnnSearchStrategy searchStrategy) : base(field, k, filter, searchStrategy)
    {
        this.target = VectorUtil.CheckFiniteFloat16(Objects.RequireNonNull(target, "target"));
    }

    public override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
    {
        KnnCollector knnCollector = knnCollectorManager.NewCollector(visitedLimit, searchStrategy, context);
        LeafReader reader = context.Reader();
        Float16VectorValues float16VectorValues = reader.GetFloat16VectorValues(field);
        if (float16VectorValues == null)
        {
            Float16VectorValues.CheckField(reader, field);
            return NO_RESULTS;
        }

        if (Math.Min(knnCollector.K(), float16VectorValues.Size()) == 0)
        {
            return NO_RESULTS;
        }

        reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        TopDocs results = knnCollector.TopDocs();
        return results != null ? results : NO_RESULTS;
    }

    internal override VectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi)
    {
        LeafReader reader = context.Reader();
        Float16VectorValues vectorValues = reader.GetFloat16VectorValues(field);
        if (vectorValues == null)
        {
            Float16VectorValues.CheckField(reader, field);
            return null;
        }

        return vectorValues.Scorer(target);
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetType().GetSimpleName() + ":");
        buffer.Append(this.field + "[" + target[0] + ",...]");
        buffer.Append("[" + k + "]");
        if (this.filter != null)
        {
            buffer.Append("[" + this.filter + "]");
        }

        return buffer.ToString();
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (base.Equals(o) == false)
            return false;
        KnnFloat16VectorQuery that = (KnnFloat16VectorQuery)o;
        return DummyArrays.Equals(target, that.target);
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + DummyArrays.GetHashCode(target);
        return result;
    }

    /// <returns>the target query vector of the search. Each vector element is a short (float16).</returns>
    public virtual short[] GetTargetCopy()
    {
        return ArrayUtil.CopyArray(target);
    }
}
