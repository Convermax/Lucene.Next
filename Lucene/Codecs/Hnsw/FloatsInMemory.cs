using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Util;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Compares a vector with others that are arrays of their own, four at a time. Java does that only with vectors in a mapped file, and compares those that
/// are being indexed one by one.
/// </summary>
internal sealed class FloatsInMemory(VectorSimilarityFunction similarity, FloatVectorValues values, float[] vector)
{
    private readonly float[] four = new float[4];

    /// <returns>the best score</returns>
    internal float BulkScore(int[] nodes, float[] scores, int numNodes)
    {
        float max = float.NegativeInfinity;
        for (int i = 0; i < numNodes; i += 4)
        {
            // where fewer are left, the first of them stands for the others
            int left = numNodes - i;
            float[] first = values.GetVectorValue(nodes[i]);
            float[] second = left > 1 ? values.GetVectorValue(nodes[i + 1]) : first;
            float[] third = left > 2 ? values.GetVectorValue(nodes[i + 2]) : first;
            float[] fourth = left > 3 ? values.GetVectorValue(nodes[i + 3]) : first;
            switch (similarity)
            {
                case VectorSimilarityFunction.Euclidean:
                    MemorySegmentBulkVectorOps.SqrDistance.SqrDistanceBulkImpl(vector, first, second, third, fourth, four);
                    break;
                case VectorSimilarityFunction.Cosine:
                    MemorySegmentBulkVectorOps.Cosine.CosineBulkImpl(vector, first, second, third, fourth, four);
                    break;
                default:
                    MemorySegmentBulkVectorOps.DotProduct.DotProductBulkImpl(vector, first, second, third, fourth, four);
                    break;
            }

            for (int k = 0; k < Math.Min(left, 4); k++)
            {
                float score = similarity switch
                {
                    VectorSimilarityFunction.Euclidean => VectorUtil.NormalizeDistanceToUnitInterval(four[k]),
                    VectorSimilarityFunction.MaximumInnerProduct => VectorUtil.ScaleMaxInnerProductScore(four[k]),
                    _ => VectorUtil.NormalizeToUnitInterval(four[k]),
                };
                scores[i + k] = score;
                max = Math.Max(max, score);
            }
        }

        return max;
    }
}
