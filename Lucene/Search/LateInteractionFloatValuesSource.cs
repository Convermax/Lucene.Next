using Lucene.Documents;
using Lucene.Index;
using static Lucene.Search.LateInteractionFloatValuesSource;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="DoubleValuesSource"/> that scores documents using similarity between a multi-vector query,
/// and indexed document multi-vectors.
/// </para>
/// <para>
/// This is useful re-ranking query results using late interaction models, where documents and
/// queries are represented as multi-vectors of composing token vectors. Document vectors are indexed
/// using <c>Lucene.Documents.LateInteractionField</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LateInteractionFloatValuesSource : DoubleValuesSource
{
    private readonly string fieldName;
    private readonly float[][] queryVector;
    private readonly VectorSimilarityFunction vectorSimilarityFunction;
    private readonly MultiVectorSimilarity scoreFunction;
    public LateInteractionFloatValuesSource(string fieldName, float[][] queryVector) : this(fieldName, queryVector, VectorSimilarityFunction.COSINE, (outer, inner, vsf) => ScoreFunction.SUM_MAX_SIM.Compare(outer, inner, vsf))
    {
    }

    public LateInteractionFloatValuesSource(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction) : this(fieldName, queryVector, vectorSimilarityFunction, (outer, inner, vsf) => ScoreFunction.SUM_MAX_SIM.Compare(outer, inner, vsf))
    {
    }

    public LateInteractionFloatValuesSource(string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction, MultiVectorSimilarity scoreFunction)
    {
        this.fieldName = Objects.RequireNonNull(fieldName);
        this.queryVector = ValidateQueryVector(queryVector);
        this.vectorSimilarityFunction = Objects.RequireNonNull(vectorSimilarityFunction);
        this.scoreFunction = Objects.RequireNonNull(scoreFunction);
    }

    private float[][] ValidateQueryVector(float[][] queryVector)
    {
        if (queryVector == null || queryVector.Length == 0)
        {
            throw new ArgumentException("queryVector must not be null or empty");
        }

        if (queryVector[0] == null || queryVector[0].Length == 0)
        {
            throw new ArgumentException("composing token vectors in provided query vector should not be null or empty");
        }

        for (int i = 1; i < queryVector.Length; i++)
        {
            if (queryVector[i] == null || queryVector[i].Length != queryVector[0].Length)
            {
                throw new ArgumentException("all composing token vectors in provided query vector should have the same length");
            }
        }

        return queryVector;
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        BinaryDocValues values = ctx.Reader().GetBinaryDocValues(fieldName);
        if (values == null)
        {
            return DoubleValues.EMPTY;
        }

        return new AnonymousDoubleValues(this, values);
    }

    private sealed class AnonymousDoubleValues : DoubleValues
    {
        public override double DoubleValue()
        {
            return this.pclass.scoreFunction(this.pclass.queryVector, LateInteractionField.Decode(values.BinaryValue()), this.pclass.vectorSimilarityFunction);
        }

        public override bool AdvanceExact(int doc)
        {
            return values.AdvanceExact(doc);
        }

        private readonly LateInteractionFloatValuesSource pclass;
        private readonly BinaryDocValues values;
        public AnonymousDoubleValues(LateInteractionFloatValuesSource pclass, BinaryDocValues values)
        {
            this.pclass = pclass;
            this.values = values;
        }
    }

    public override bool NeedsScores()
    {
        return false;
    }

    public override DoubleValuesSource Rewrite(IndexSearcher reader)
    {
        return this;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName, Arrays.DeepHashCode(queryVector), vectorSimilarityFunction, scoreFunction);
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        LateInteractionFloatValuesSource other = (LateInteractionFloatValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && vectorSimilarityFunction == other.vectorSimilarityFunction && scoreFunction == other.scoreFunction && Arrays.DeepEquals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "LateInteractionFloatValuesSource(fieldName=" + fieldName + " similarityFunction=" + vectorSimilarityFunction + " scoreFunction=" + scoreFunction.GetType() + " queryVector=" + Arrays.DeepToString(queryVector) + ")";
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }

    /// <summary>
    /// Defines the function to compute similarity score between query and document multi-vectors
    /// </summary>
    public enum ScoreFunction
    {
        // Computes the sum of max similarity between query and document vectors
         // /**
        //  * Computes the sum of max similarity between query and document vectors
        //  */
        // SUM_MAX_SIM {
        //
        //     @Override
        //     public float compare(float[][] queryVector, float[][] docVector, VectorSimilarityFunction vectorSimilarityFunction) {
        //         if (docVector.length == 0) {
        //             return float.MinValue;
        //         }
        //         float result = 0f;
        //         for (float[] q : queryVector) {
        //             float maxSim = float.MinValue;
        //             for (float[] d : docVector) {
        //                 if (q.length != d.length) {
        //                     throw new IllegalArgumentException("Provided multi-vectors are incompatible. " + "Their composing token vectors should have the same dimension, got " + q.length + " != " + d.length);
        //                 }
        //                 maxSim = Float.max(maxSim, vectorSimilarityFunction.compare(q, d));
        //             }
        //             result += maxSim;
        //         }
        //         return result;
        //     }
        // }
        //
        /// <summary>
        /// Computes the sum of max similarity between query and document vectors
        /// </summary>
        SUM_MAX_SIM
    }
}

public static class ScoreFunctionUtils
{
    public static float Compare(this ScoreFunction sf, float[][] queryVector, float[][] docVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        switch (sf)
        {
            case ScoreFunction.SUM_MAX_SIM:
                if (docVector.Length == 0)
                {
                    return float.Epsilon;
                }
                float result = 0f;
                foreach (float[] q in queryVector)
                {
                    float maxSim = float.Epsilon;
                    foreach (float[] d in docVector)
                    {
                        if (q.Length != d.Length)
                        {
                            throw new InvalidOperationException("Provided multi-vectors are incompatible. " + "Their composing token vectors should have the same dimension, got " + q.Length + " != " + d.Length);
                        }
                        maxSim = Math.Max(maxSim, vectorSimilarityFunction.Compare(q, d));
                    }
                    result += maxSim;
                }
                return result;
            default:
                throw new NotImplementedException();
        }
    }
}
