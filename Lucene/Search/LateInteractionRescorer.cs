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
public class LateInteractionRescorer : DoubleValuesSourceRescorer
{
    public LateInteractionRescorer(LateInteractionFloatValuesSource valuesSource) : base(valuesSource)
    {
    }

    /// <summary>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// </summary>
    public static LateInteractionRescorer Create(string fieldName, float[][] queryVector)
    {
        return Create(fieldName, queryVector, VectorSimilarityFunction.COSINE);
    }

    /// <summary>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// 
    /// <p>Top N results from a first pass query are rescored based on the similarity between {@code
    /// queryVector} and the multi-vector indexed in {@code fieldName}. If document does not have a
    /// value indexed in {@code fieldName}, a 0f score is assigned.
    /// </summary>
    /// <param name = "fieldName">the {@link Lucene.document.LateInteractionField} used for
    ///     reranking.</param>
    /// <param name = "queryVector">query multi-vector to use for similarity comparison</param>
    /// <param name = "vectorSimilarityFunction">function used for vector similarity comparisons</param>
    public static LateInteractionRescorer Create(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new LateInteractionRescorer(valuesSource);
    }

    protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
    {
        return valuePresent ? (float)(sourceValue) : 0F;
    }

    /// <summary>
    /// Creates a LateInteractionRescorer for provided query vector.
    /// 
    /// <p>Top N results from a first pass query are rescored based on the similarity between {@code
    /// queryVector} and the multi-vector indexed in {@code fieldName}. Falls back to score from the
    /// first pass query if a document does not have a value indexed in {@code fieldName}.
    /// </summary>
    /// <param name = "fieldName">the {@link Lucene.document.LateInteractionField} used for
    ///     reranking.</param>
    /// <param name = "queryVector">query multi-vector to use for similarity comparison</param>
    /// <param name = "vectorSimilarityFunction">function used for vector similarity comparisons.</param>
    public static LateInteractionRescorer WithFallbackToFirstPassScore(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new AnonymousLateInteractionRescorer(valuesSource);
    }

    private sealed class AnonymousLateInteractionRescorer : LateInteractionRescorer
    {
        public AnonymousLateInteractionRescorer(LateInteractionFloatValuesSource valuesSource) : base(valuesSource)
        {
        }

        protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
        {
            return valuePresent ? (float)(sourceValue) : firstPassScore;
        }
    }
}