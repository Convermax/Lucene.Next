using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Knn;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
public class FloatVectorSimilarityQuery : AbstractVectorSimilarityQuery
{
    private readonly float[] target;
    /// <summary>
    /// Search for all (approximate) float vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the cost of
    /// the filter, and then falls back to exact search if results are incomplete.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
    /// <param name = "target">the target of the search.</param>
    /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
    /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
    /// <param name = "filter">a filter applied before the vector search.</param>
    public FloatVectorSimilarityQuery(string field, float[] target, float traversalSimilarity, float resultSimilarity, Query filter) : base(field, traversalSimilarity, resultSimilarity, filter)
    {
        this.target = VectorUtil.CheckFinite(Objects.RequireNonNull(target, "target"));
    }

    /// <summary>
    /// Search for all (approximate) float vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
    /// <param name = "target">the target of the search.</param>
    /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
    /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
    public FloatVectorSimilarityQuery(string field, float[] target, float traversalSimilarity, float resultSimilarity) : this(field, target, traversalSimilarity, resultSimilarity, null)
    {
    }

    /// <summary>
    /// Search for all (approximate) float vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the cost of
    /// the filter, and then falls back to exact search if results are incomplete.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
    /// <param name = "target">the target of the search.</param>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    /// <param name = "filter">a filter applied before the vector search.</param>
    public FloatVectorSimilarityQuery(string field, float[] target, float resultSimilarity, Query filter) : this(field, target, resultSimilarity, resultSimilarity, filter)
    {
    }

    /// <summary>
    /// Search for all (approximate) float vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a {@link KnnFloatVectorField}.</param>
    /// <param name = "target">the target of the search.</param>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    public FloatVectorSimilarityQuery(string field, float[] target, float resultSimilarity) : this(field, target, resultSimilarity, resultSimilarity, null)
    {
    }

    internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
    {
        FloatVectorValues vectorValues = context.Reader().GetFloatVectorValues(field);
        if (vectorValues == null)
        {
            return null;
        }

        return vectorValues.Scorer(target);
    }

    protected override TopDocs ApproximateSearch(LeafReaderContext context, Bits acceptDocs, int visitLimit, KnnCollectorManager knnCollectorManager)
    {
        KnnCollector collector = knnCollectorManager.NewCollector(visitLimit, context);
        context.Reader().SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    public override string ToString(string field)
    {
        return String.Format(Locale.ROOT, "%s[field=%s target=[%f...] traversalSimilarity=%f resultSimilarity=%f filter=%s]", GetType().GetSimpleName(), field, target[0], traversalSimilarity, resultSimilarity, filter);
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o) && base.Equals(o) && DummyArrays.Equals(target, ((FloatVectorSimilarityQuery)(o)).target);
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + DummyArrays.GetHashCode(target);
        return result;
    }
}