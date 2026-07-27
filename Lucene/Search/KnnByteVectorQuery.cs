using static Lucene.Search.Knn.KnnSearchStrategy.Hnsw;
using Lucene.Codecs;
using Lucene.Document;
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

namespace Lucene.Search;
public class KnnByteVectorQuery : AbstractKnnVectorQuery
{
    private static readonly TopDocs NO_RESULTS = TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
    protected readonly byte[] target;
    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnByteVectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <exception cref = "IllegalArgumentException">if <code>k</code> is less than 1</exception>
    public KnnByteVectorQuery(string field, byte[] target, int k) : this(field, target, k, null)
    {
    }

    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnByteVectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <param name = "filter">a filter applied before the vector search</param>
    /// <exception cref = "IllegalArgumentException">if <code>k</code> is less than 1</exception>
    public KnnByteVectorQuery(string field, byte[] target, int k, Query filter) : this(field, target, k, filter, DEFAULT)
    {
    }

    /// <summary>
    /// Find the <code>k</code> nearest documents to the target vector according to the vectors in the
    /// given field. <code>target</code> vector.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnByteVectorField}.</param>
    /// <param name = "target">the target of the search</param>
    /// <param name = "k">the number of documents to find</param>
    /// <param name = "filter">a filter applied before the vector search</param>
    /// <param name = "searchStrategy">the search strategy to use. If null, the default strategy will be used.
    ///     The underlying format may not support all strategies and is free to ignore the requested
    ///     strategy.</param>
    /// <remarks>@lucene.experimental</remarks>
    public KnnByteVectorQuery(string field, byte[] target, int k, Query filter, KnnSearchStrategy searchStrategy) : base(field, k, filter, searchStrategy)
    {
        this.target = Objects.RequireNonNull(target, "target");
    }

    public override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
    {
        KnnCollector knnCollector = knnCollectorManager.NewCollector(visitedLimit, searchStrategy, context);
        LeafReader reader = context.Reader();
        ByteVectorValues byteVectorValues = reader.GetByteVectorValues(field);
        if (byteVectorValues == null)
        {
            ByteVectorValues.CheckField(reader, field);
            return NO_RESULTS;
        }

        if (Math.Min(knnCollector.K(), byteVectorValues.Size()) == 0)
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
        ByteVectorValues vectorValues = reader.GetByteVectorValues(field);
        if (vectorValues == null)
        {
            ByteVectorValues.CheckField(reader, field);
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
        KnnByteVectorQuery that = (KnnByteVectorQuery)(o);
        return DummyArrays.Equals(target, that.target);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(base.GetHashCode(), DummyArrays.GetHashCode(target));
    }

    /// <summary>
    /// </summary>
    /// <returns>the target query vector of the search. Each vector element is a byte.</returns>
    public virtual byte[] GetTargetCopy()
    {
        return ArrayUtil.CopyArray(target);
    }
}