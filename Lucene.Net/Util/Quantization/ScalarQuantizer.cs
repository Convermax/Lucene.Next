using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util.Quantization;
public class ScalarQuantizer
{
    public static readonly int SCALAR_QUANTIZATION_SAMPLE_SIZE = 25000;
    // 20*dimension provides protection from extreme confidence intervals
    // and also prevents humongous allocations
    internal static readonly int SCRATCH_SIZE = 20;
    private readonly float alpha;
    private readonly float scale;
    private readonly byte bits;
    private readonly float minQuantile, maxQuantile;
    /// <summary>
    /// </summary>
    /// <param name = "minQuantile">the lower quantile of the distribution</param>
    /// <param name = "maxQuantile">the upper quantile of the distribution</param>
    /// <param name = "bits">the number of bits to use for quantization</param>
    public ScalarQuantizer(float minQuantile, float maxQuantile, byte bits)
    {
        if (Float.IsNaN(minQuantile) || Float.IsInfinite(minQuantile) || Float.IsNaN(maxQuantile) || Float.IsInfinite(maxQuantile))
        {
            throw new InvalidOperationException("Scalar quantizer does not support infinite or NaN values");
        }

        if (!(maxQuantile >= minQuantile))
            Debug.Fail("maxQuantile>=minQuantile");
        if (!(bits > 0 && bits <= 8))
            Debug.Fail("bits>0&&bits<=8");
        this.minQuantile = minQuantile;
        this.maxQuantile = maxQuantile;
        this.bits = bits;
        float divisor = (float)(((1 << bits) - 1));
        this.scale = divisor / (maxQuantile - minQuantile);
        this.alpha = (maxQuantile - minQuantile) / divisor;
    }

    /// <summary>
    /// Quantize a float vector into a byte vector
    /// </summary>
    /// <param name = "src">the source vector</param>
    /// <param name = "dest">the destination vector</param>
    /// <param name = "similarityFunction">the similarity function used to calculate the quantile</param>
    /// <returns>the corrective offset that needs to be applied to the score</returns>
    public virtual float Quantize(float[] src, byte[] dest, VectorSimilarityFunction similarityFunction)
    {
        if (!(src.Length == dest.Length))
            Debug.Fail("src.length==dest.length");
        if (!(similarityFunction != VectorSimilarityFunction.COSINE || VectorUtil.IsUnitVector(src)))
            Debug.Fail("similarityFunction!=VectorSimilarityFunction.COSINE||VectorUtil.IsUnitVector(src)");
        float correction = 0;
        for (int i = 0; i < src.Length; i++)
        {
            correction += QuantizeFloat(src[i], dest, i);
        }

        if (similarityFunction.Equals(VectorSimilarityFunction.EUCLIDEAN))
        {
            return 0;
        }

        return correction;
    }

    private float QuantizeFloat(float v, byte[] dest, int destIndex)
    {
        if (!(dest == null || destIndex < dest.Length))
            Debug.Fail("dest==null||destIndex<dest.length");
        // Make sure the value is within the quantile range, cutting off the tails
        // see first parenthesis in equation: byte = (float - minQuantile) * 127/(maxQuantile -
        // minQuantile)
        float dx = v - minQuantile;
        float dxc = Math.Max(minQuantile, Math.Min(maxQuantile, v)) - minQuantile;
        // Scale the value to the range [0, 127], this is our quantized value
        // scale = 127/(maxQuantile - minQuantile)
        float dxs = scale * dxc;
        // We multiply by `alpha` here to get the quantized value back into the original range
        // to aid in calculating the corrective offset
        float dxq = Math.Round(dxs) * alpha;
        if (dest != null)
        {
            dest[destIndex] = (byte)(Math.Round(dxs));
        }

        // Calculate the corrective offset that needs to be applied to the score
        // in addition to the `byte * minQuantile * alpha` term in the equation
        // we add the `(dx - dxq) * dxq` term to account for the fact that the quantized value
        // will be rounded to the nearest whole number and lose some accuracy
        // Additionally, we account for the global correction of `minQuantile^2` in the equation
        return minQuantile * (v - minQuantile / 2.0F) + (dx - dxq) * dxq;
    }

    /// <summary>
    /// Recalculate the old score corrective value given new current quantiles
    /// </summary>
    /// <param name = "quantizedVector">the old vector</param>
    /// <param name = "oldQuantizer">the old quantizer</param>
    /// <param name = "similarityFunction">the similarity function used to calculate the quantile</param>
    /// <returns>the new offset</returns>
    public virtual float RecalculateCorrectiveOffset(byte[] quantizedVector, ScalarQuantizer oldQuantizer, VectorSimilarityFunction similarityFunction)
    {
        if (similarityFunction.Equals(VectorSimilarityFunction.EUCLIDEAN))
        {
            return 0F;
        }

        float correctiveOffset = 0F;
        for (int i = 0; i < quantizedVector.Length; i++)
        {
            // dequantize the old value in order to recalculate the corrective offset
            float v = (oldQuantizer.alpha * quantizedVector[i]) + oldQuantizer.minQuantile;
            correctiveOffset += QuantizeFloat(v, null, 0);
        }

        return correctiveOffset;
    }

    /// <summary>
    /// Dequantize a byte vector into a float vector
    /// </summary>
    /// <param name = "src">the source vector</param>
    /// <param name = "dest">the destination vector</param>
    internal virtual void DeQuantize(byte[] src, float[] dest)
    {
        if (!(src.Length == dest.Length))
            Debug.Fail("src.length==dest.length");
        for (int i = 0; i < src.Length; i++)
        {
            dest[i] = (alpha * src[i]) + minQuantile;
        }
    }

    public virtual float GetLowerQuantile()
    {
        return minQuantile;
    }

    public virtual float GetUpperQuantile()
    {
        return maxQuantile;
    }

    public virtual float GetConstantMultiplier()
    {
        return alpha * alpha;
    }

    public virtual byte GetBits()
    {
        return bits;
    }

    public override string ToString()
    {
        return "ScalarQuantizer{" + "minQuantile=" + minQuantile + ", maxQuantile=" + maxQuantile + ", bits=" + bits + '}';
    }

    private static readonly Random random = new Random(42);
    private static int[] ReservoirSampleIndices(int numFloatVecs, int sampleSize)
    {
        int[] vectorsToTake = IntStream.Range(0, sampleSize).ToArray();
        for (int i = sampleSize; i < numFloatVecs; i++)
        {
            int j = random.NextInt(i + 1);
            if (j < sampleSize)
            {
                vectorsToTake[j] = i;
            }
        }

        DummyArrays.Sort(vectorsToTake);
        return vectorsToTake;
    }

    /// <summary>
    /// This will read the float vector values and calculate the quantiles. If the number of float
    /// vectors is less than {@link #SCALAR_QUANTIZATION_SAMPLE_SIZE} then all the values will be read
    /// and the quantiles calculated. If the number of float vectors is greater than {@link
    /// #SCALAR_QUANTIZATION_SAMPLE_SIZE} then a random sample of {@link
    /// #SCALAR_QUANTIZATION_SAMPLE_SIZE} will be read and the quantiles calculated.
    /// </summary>
    /// <param name = "floatVectorValues">the float vector values from which to calculate the quantiles</param>
    /// <param name = "confidenceInterval">the confidence interval used to calculate the quantiles</param>
    /// <param name = "totalVectorCount">the total number of live float vectors in the index. This is vital for
    ///     accounting for deleted documents when calculating the quantiles.</param>
    /// <param name = "bits">the number of bits to use for quantization</param>
    /// <returns>A new {@link ScalarQuantizer} instance</returns>
    /// <exception cref = "IOException">if there is an error reading the float vector values</exception>
    public static ScalarQuantizer FromVectors(FloatVectorValues floatVectorValues, float confidenceInterval, int totalVectorCount, byte bits)
    {
        return FromVectors(floatVectorValues, confidenceInterval, totalVectorCount, bits, SCALAR_QUANTIZATION_SAMPLE_SIZE);
    }

    internal static ScalarQuantizer FromVectors(FloatVectorValues floatVectorValues, float confidenceInterval, int totalVectorCount, byte bits, int quantizationSampleSize)
    {
        if (!(0.9F <= confidenceInterval && confidenceInterval <= 1F))
            Debug.Fail("0.9F<=confidenceInterval&&confidenceInterval<=1F");
        if (!(quantizationSampleSize > SCRATCH_SIZE))
            Debug.Fail("quantizationSampleSize>SCRATCH_SIZE");
        if (totalVectorCount == 0)
        {
            return new ScalarQuantizer(0F, 0F, bits);
        }

        KnnVectorValues.DocIndexIterator iterator = floatVectorValues.GetEnumerator();
        if (confidenceInterval == 1F)
        {
            float min = Float.POSITIVE_INFINITY;
            float max = Float.NEGATIVE_INFINITY;
            while (iterator.NextDoc() != NO_MORE_DOCS)
            {
                foreach (float v in floatVectorValues.VectorValue(iterator.Index()))
                {
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }
            }

            return new ScalarQuantizer(min, max, bits);
        }

        float[] quantileGatheringScratch = new float[floatVectorValues.Dimension() * Math.Min(SCRATCH_SIZE, totalVectorCount)];
        int count = 0;
        double[] upperSum = new double[1];
        double[] lowerSum = new double[1];
        float[] confidenceIntervals = new float[]
        {
            confidenceInterval
        };
        if (totalVectorCount <= quantizationSampleSize)
        {
            int scratchSize = Math.Min(SCRATCH_SIZE, totalVectorCount);
            int i = 0;
            while (iterator.NextDoc() != NO_MORE_DOCS)
            {
                float[] vectorValue = floatVectorValues.VectorValue(iterator.Index());
                Array.Copy(vectorValue, 0, quantileGatheringScratch, i * vectorValue.Length, vectorValue.Length);
                i++;
                if (i == scratchSize)
                {
                    ExtractQuantiles(confidenceIntervals, quantileGatheringScratch, upperSum, lowerSum);
                    i = 0;
                    count++;
                }
            }

            // Note, we purposefully don't use the rest of the scratch state if we have fewer than
            // `SCRATCH_SIZE` vectors, mainly because if we are sampling so few vectors then we don't
            // want to be adversely affected by the extreme confidence intervals over small sample sizes
            return new ScalarQuantizer((float)(lowerSum[0]) / count, (float)(upperSum[0]) / count, bits);
        }

        int[] vectorsToTake = ReservoirSampleIndices(totalVectorCount, quantizationSampleSize);
        int index = 0;
        int idx = 0;
        foreach (int i in vectorsToTake)
        {
            while (index <= i)
            {
                // We cannot use `advance(docId)` as MergedVectorValues does not support it
                iterator.NextDoc();
                index++;
            }

            if (!(iterator.DocID() != NO_MORE_DOCS))
                Debug.Fail("iterator.DocID()!=NO_MORE_DOCS");
            float[] vectorValue = floatVectorValues.VectorValue(iterator.Index());
            Array.Copy(vectorValue, 0, quantileGatheringScratch, idx * vectorValue.Length, vectorValue.Length);
            idx++;
            if (idx == SCRATCH_SIZE)
            {
                ExtractQuantiles(confidenceIntervals, quantileGatheringScratch, upperSum, lowerSum);
                count++;
                idx = 0;
            }
        }

        return new ScalarQuantizer((float)(lowerSum[0]) / count, (float)(upperSum[0]) / count, bits);
    }

    public static ScalarQuantizer FromVectorsAutoInterval(FloatVectorValues floatVectorValues, VectorSimilarityFunction function, int totalVectorCount, byte bits)
    {
        if (!(function != VectorSimilarityFunction.COSINE))
            Debug.Fail("function!=VectorSimilarityFunction.COSINE");
        if (totalVectorCount == 0)
        {
            return new ScalarQuantizer(0F, 0F, bits);
        }

        int sampleSize = Math.Min(totalVectorCount, 1000);
        float[] quantileGatheringScratch = new float[floatVectorValues.Dimension() * Math.Min(SCRATCH_SIZE, totalVectorCount)];
        int count = 0;
        double[] upperSum = new double[2];
        double[] lowerSum = new double[2];
        IList<float[]> sampledDocs = new List(sampleSize);
        float[] confidenceIntervals = new float[]
        {
            1 - Math.Min(32, floatVectorValues.Dimension() / 10F) / (floatVectorValues.Dimension() + 1),
            1 - 1F / (floatVectorValues.Dimension() + 1)
        };
        KnnVectorValues.DocIndexIterator iterator = floatVectorValues.GetEnumerator();
        if (totalVectorCount <= sampleSize)
        {
            int scratchSize = Math.Min(SCRATCH_SIZE, totalVectorCount);
            int i = 0;
            while (iterator.NextDoc() != NO_MORE_DOCS)
            {
                GatherSample(floatVectorValues.VectorValue(iterator.Index()), quantileGatheringScratch, sampledDocs, i);
                i++;
                if (i == scratchSize)
                {
                    ExtractQuantiles(confidenceIntervals, quantileGatheringScratch, upperSum, lowerSum);
                    i = 0;
                    count++;
                }
            }
        }
        else
        {
            // Reservoir sample the vector ordinals we want to read
            int[] vectorsToTake = ReservoirSampleIndices(totalVectorCount, 1000);
            // TODO make this faster by .advance()ing & dual iterator
            int index = 0;
            int idx = 0;
            foreach (int i in vectorsToTake)
            {
                while (index <= i)
                {
                    // We cannot use `advance(docId)` as MergedVectorValues does not support it
                    iterator.NextDoc();
                    index++;
                }

                if (!(iterator.DocID() != NO_MORE_DOCS))
                    Debug.Fail("iterator.DocID()!=NO_MORE_DOCS");
                GatherSample(floatVectorValues.VectorValue(iterator.Index()), quantileGatheringScratch, sampledDocs, idx);
                idx++;
                if (idx == SCRATCH_SIZE)
                {
                    ExtractQuantiles(confidenceIntervals, quantileGatheringScratch, upperSum, lowerSum);
                    count++;
                    idx = 0;
                }
            }
        }

        // Here we gather the upper and lower bounds for the quantile grid search
        float al = (float)(lowerSum[1]) / count;
        float bu = (float)(upperSum[1]) / count;
        float au = (float)(lowerSum[0]) / count;
        float bl = (float)(upperSum[0]) / count;
        if (Float.IsNaN(al) || Float.IsInfinite(al) || Float.IsNaN(au) || Float.IsInfinite(au) || Float.IsNaN(bl) || Float.IsInfinite(bl) || Float.IsNaN(bu) || Float.IsInfinite(bu))
        {
            throw new InvalidOperationException("Quantile calculation resulted in NaN or infinite values");
        }

        float[] lowerCandidates = new float[16];
        float[] upperCandidates = new float[16];
        int idx = 0;
        for (float i = 0F; i < 32F; i += 2F)
        {
            lowerCandidates[idx] = al + i * (au - al) / 32F;
            upperCandidates[idx] = bl + i * (bu - bl) / 32F;
            idx++;
        }

        // Now we need to find the best candidate pair by correlating the true quantized nearest
        // neighbor scores
        // with the float vector scores
        IList<ScoreDocsAndScoreVariance> nearestNeighbors = FindNearestNeighbors(sampledDocs, function);
        float[] bestPair = CandidateGridSearch(nearestNeighbors, sampledDocs, lowerCandidates, upperCandidates, function, bits);
        return new ScalarQuantizer(bestPair[0], bestPair[1], bits);
    }

    private static void ExtractQuantiles(float[] confidenceIntervals, float[] quantileGatheringScratch, double[] upperSum, double[] lowerSum)
    {
        if (!(confidenceIntervals.Length == upperSum.Length && confidenceIntervals.Length == lowerSum.Length))
            Debug.Fail("confidenceIntervals.length==upperSum.length&&confidenceIntervals.length==lowerSum.length");
        for (int i = 0; i < confidenceIntervals.Length; i++)
        {
            float[] upperAndLower = GetUpperAndLowerQuantile(quantileGatheringScratch, confidenceIntervals[i]);
            upperSum[i] += upperAndLower[1];
            lowerSum[i] += upperAndLower[0];
        }
    }

    private static void GatherSample(float[] vectorValue, float[] quantileGatheringScratch, IList<float[]> sampledDocs, int i)
    {
        float[] copy = new float[vectorValue.Length];
        Array.Copy(vectorValue, 0, copy, 0, vectorValue.Length);
        sampledDocs.Add(copy);
        Array.Copy(vectorValue, 0, quantileGatheringScratch, i * vectorValue.Length, vectorValue.Length);
    }

    private static float[] CandidateGridSearch(IList<ScoreDocsAndScoreVariance> nearestNeighbors, IList<float[]> vectors, float[] lowerCandidates, float[] upperCandidates, VectorSimilarityFunction function, byte bits)
    {
        double maxCorr = Double.NEGATIVE_INFINITY;
        float bestLower = 0F;
        float bestUpper = 0F;
        ScoreErrorCorrelator scoreErrorCorrelator = new ScoreErrorCorrelator(function, nearestNeighbors, vectors, bits);
        // first do a coarse grained search to find the initial best candidate pair
        int bestQuandrantLower = 0;
        int bestQuandrantUpper = 0;
        for (int i = 0; i < lowerCandidates.Length; i += 4)
        {
            float lower = lowerCandidates[i];
            if (Float.IsNaN(lower) || Float.IsInfinite(lower))
            {
                if (!(false))
                    Debug.Fail("Lower candidate is NaN or infinite");
                continue;
            }

            for (int j = 0; j < upperCandidates.Length; j += 4)
            {
                float upper = upperCandidates[j];
                if (Float.IsNaN(upper) || Float.IsInfinite(upper))
                {
                    if (!(false))
                        Debug.Fail("Upper candidate is NaN or infinite");
                    continue;
                }

                if (upper <= lower)
                {
                    continue;
                }

                double mean = scoreErrorCorrelator.ScoreErrorCorrelation(lower, upper);
                if (mean > maxCorr)
                {
                    maxCorr = mean;
                    bestLower = lower;
                    bestUpper = upper;
                    bestQuandrantLower = i;
                    bestQuandrantUpper = j;
                }
            }
        }

        // Now search within the best quadrant
        for (int i = bestQuandrantLower + 1; i < bestQuandrantLower + 4; i++)
        {
            for (int j = bestQuandrantUpper + 1; j < bestQuandrantUpper + 4; j++)
            {
                float lower = lowerCandidates[i];
                float upper = upperCandidates[j];
                if (Float.IsNaN(lower) || Float.IsInfinite(lower) || Float.IsNaN(upper) || Float.IsInfinite(upper))
                {
                    if (!(false))
                        Debug.Fail("Lower or upper candidate is NaN or infinite");
                    continue;
                }

                if (upper <= lower)
                {
                    continue;
                }

                double mean = scoreErrorCorrelator.ScoreErrorCorrelation(lower, upper);
                if (mean > maxCorr)
                {
                    maxCorr = mean;
                    bestLower = lower;
                    bestUpper = upper;
                }
            }
        }

        return new float[]
        {
            bestLower,
            bestUpper
        };
    }

    /// <summary>
    /// </summary>
    /// <param name = "vectors">The vectors to find the nearest neighbors for each other</param>
    /// <param name = "similarityFunction">The similarity function to use</param>
    /// <returns>The top 10 nearest neighbors for each vector from the vectors list</returns>
    private static IList<ScoreDocsAndScoreVariance> FindNearestNeighbors(IList<float[]> vectors, VectorSimilarityFunction similarityFunction)
    {
        IList<HitQueue> queues = new List(vectors.Count);
        queues.Add(new HitQueue(10, false));
        for (int i = 0; i < vectors.Count; i++)
        {
            float[] vector = vectors[i];
            for (int j = i + 1; j < vectors.Count; j++)
            {
                float[] otherVector = vectors[j];
                float score = similarityFunction.Compare(vector, otherVector);
                // initialize the rest of the queues
                if (queues.Count <= j)
                {
                    queues.Add(new HitQueue(10, false));
                }

                queues[i].InsertWithOverflow(new ScoreDoc(j, score));
                queues[j].InsertWithOverflow(new ScoreDoc(i, score));
            }
        }

        // Extract the top 10 from each queue
        IList<ScoreDocsAndScoreVariance> result = new List(vectors.Count);
        OnlineMeanAndVar meanAndVar = new OnlineMeanAndVar();
        for (int i = 0; i < vectors.Count; i++)
        {
            HitQueue queue = queues[i];
            ScoreDoc[] scoreDocs = new ScoreDoc[queue.Count()];
            for (int j = queue.Count() - 1; j >= 0; j--)
            {
                scoreDocs[j] = queue.Pop();
                if (!(scoreDocs[j] != null))
                    Debug.Fail("scoreDocs[j]!=null");
                meanAndVar.Add(scoreDocs[j].score);
            }

            result.Add(new ScoreDocsAndScoreVariance(scoreDocs, meanAndVar.Var()));
            meanAndVar.Reset();
        }

        return result;
    }

    /// <summary>
    /// Takes an array of floats, sorted or not, and returns a minimum and maximum value. These values
    /// are such that they reside on the `(1 - confidenceInterval)/2` and `confidenceInterval/2`
    /// percentiles. Example: providing floats `[0..100]` and asking for `90` quantiles will return `5`
    /// and `95`.
    /// </summary>
    /// <param name = "arr">array of floats</param>
    /// <param name = "confidenceInterval">the configured confidence interval</param>
    /// <returns>lower and upper quantile values</returns>
    internal static float[] GetUpperAndLowerQuantile(float[] arr, float confidenceInterval)
    {
        if (!(arr.Length > 0))
            Debug.Fail("arr.length>0");
        // If we have 1 or 2 values, we can't calculate the quantiles, simply return the min and max
        if (arr.Length <= 2)
        {
            DummyArrays.Sort(arr);
            return new float[]
            {
                arr[0],
                arr[arr.Length - 1]
            };
        }

        int selectorIndex = (int)((arr.Length * (1F - confidenceInterval) / 2F + 0.5F));
        if (selectorIndex > 0)
        {
            Selector selector = new FloatSelector(arr);
            selector.Select(0, arr.Length, arr.Length - selectorIndex);
            selector.Select(0, arr.Length - selectorIndex, selectorIndex);
        }

        float min = Float.POSITIVE_INFINITY;
        float max = Float.NEGATIVE_INFINITY;
        for (int i = selectorIndex; i < arr.Length - selectorIndex; i++)
        {
            min = Math.Min(arr[i], min);
            max = Math.Max(arr[i], max);
        }

        return new float[]
        {
            min,
            max
        };
    }

    private class FloatSelector : IntroSelector
    {
        internal float pivot = Float.NaN;
        private readonly float[] arr;
        private FloatSelector(float[] arr)
        {
            this.arr = arr;
        }

        protected override void SetPivot(int i)
        {
            pivot = arr[i];
        }

        protected override int ComparePivot(int j)
        {
            return Float.Compare(pivot, arr[j]);
        }

        protected override void Swap(int i, int j)
        {
            float tmp = arr[i];
            arr[i] = arr[j];
            arr[j] = tmp;
        }
    }

    private record ScoreDocsAndScoreVariance(ScoreDoc[] scoreDocs, float scoreVariance)
    {
    }

    private class OnlineMeanAndVar
    {
        private double mean = 0.0;
        private double var = 0.0;
        private int n = 0;
        internal virtual void Reset()
        {
            mean = 0.0;
            var = 0.0;
            n = 0;
        }

        internal virtual void Add(double x)
        {
            n++;
            double delta = x - mean;
            mean += delta / n;
            var += delta * (x - mean);
        }

        internal virtual float Var()
        {
            return (float)((var / (n - 1)));
        }
    }

    /// <summary>
    /// This class is used to correlate the scores of the nearest neighbors with the errors in the
    /// scores. This is used to find the best quantile pair for the scalar quantizer.
    /// </summary>
    private class ScoreErrorCorrelator
    {
        private readonly OnlineMeanAndVar corr = new OnlineMeanAndVar();
        private readonly OnlineMeanAndVar errors = new OnlineMeanAndVar();
        private readonly VectorSimilarityFunction function;
        private readonly IList<ScoreDocsAndScoreVariance> nearestNeighbors;
        private readonly IList<float[]> vectors;
        private readonly byte[] query;
        private readonly byte[] vector;
        private readonly byte bits;
        public ScoreErrorCorrelator(VectorSimilarityFunction function, IList<ScoreDocsAndScoreVariance> nearestNeighbors, IList<float[]> vectors, byte bits)
        {
            this.function = function;
            this.nearestNeighbors = nearestNeighbors;
            this.vectors = vectors;
            this.query = new byte[vectors[0].Length];
            this.vector = new byte[vectors[0].Length];
            this.bits = bits;
        }

        internal virtual double ScoreErrorCorrelation(float lowerQuantile, float upperQuantile)
        {
            corr.Reset();
            ScalarQuantizer quantizer = new ScalarQuantizer(lowerQuantile, upperQuantile, bits);
            ScalarQuantizedVectorSimilarity scalarQuantizedVectorSimilarity = ScalarQuantizedVectorSimilarity.FromVectorSimilarity(function, quantizer.GetConstantMultiplier(), quantizer.bits);
            for (int i = 0; i < nearestNeighbors.Count; i++)
            {
                float queryCorrection = quantizer.Quantize(vectors[i], query, function);
                ScoreDocsAndScoreVariance scoreDocsAndScoreVariance = nearestNeighbors[i];
                ScoreDoc[] scoreDocs = scoreDocsAndScoreVariance.ScoreDocs();
                float scoreVariance = scoreDocsAndScoreVariance.scoreVariance;
                // calculate the score for the vector against its nearest neighbors but with quantized
                // scores now
                errors.Reset();
                foreach (ScoreDoc scoreDoc in scoreDocs)
                {
                    float vectorCorrection = quantizer.Quantize(vectors[scoreDoc.doc], vector, function);
                    float qScore = scalarQuantizedVectorSimilarity.Score(query, queryCorrection, vector, vectorCorrection);
                    errors.Add(qScore - scoreDoc.score);
                }

                corr.Add(1 - errors.Var() / scoreVariance);
            }

            return Double.IsNaN(corr.mean) ? 0.0 : corr.mean;
        }
    }
}
