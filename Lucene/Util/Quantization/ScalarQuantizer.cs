using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Quantization;

/// <summary>
/// <para>
/// Will scalar quantize float vectors into `int8` byte values. This is a lossy transformation.
/// Scalar quantization works by first calculating the quantiles of the float vector values. The
/// quantiles are calculated using the configured confidence interval. The [minQuantile, maxQuantile]
/// are then used to scale the values into the range [0, 127] and bucketed into the nearest byte
/// values.
///
/// <para><b>How Scalar Quantization Works</b></para>
/// </para>
/// <para>
/// The basic mathematical equations behind this are fairly straight forward and based on min/max
/// normalization. Given a float vector `v` and a confidenceInterval `q` we can calculate the
/// quantiles of the vector values [minQuantile, maxQuantile].
/// </para>
/// <code>
///   byte = (float - minQuantile) * 127/(maxQuantile - minQuantile)
///   float = (maxQuantile - minQuantile)/127 * byte + minQuantile
/// </code>
/// <para>
/// This then means to multiply two float values together (e.g. dot_product) we can do the
/// following:
/// </para>
/// <code>
///   float1 * float2 ~= (byte1 * (maxQuantile - minQuantile)/127 + minQuantile) * (byte2 * (maxQuantile - minQuantile)/127 + minQuantile)
///   float1 * float2 ~= (byte1 * byte2 * (maxQuantile - minQuantile)^2)/(127^2) + (byte1 * minQuantile * (maxQuantile - minQuantile)/127) + (byte2 * minQuantile * (maxQuantile - minQuantile)/127) + minQuantile^2
///   let alpha = (maxQuantile - minQuantile)/127
///   float1 * float2 ~= (byte1 * byte2 * alpha^2) + (byte1 * minQuantile * alpha) + (byte2 * minQuantile * alpha) + minQuantile^2
/// </code>
/// <para>
/// The expansion for square distance is much simpler:
/// </para>
/// <code>
///  square_distance = (float1 - float2)^2
///  (float1 - float2)^2 ~= (byte1 * alpha + minQuantile - byte2 * alpha - minQuantile)^2
///  = (alpha*byte1 + minQuantile)^2 + (alpha*byte2 + minQuantile)^2 - 2*(alpha*byte1 + minQuantile)(alpha*byte2 + minQuantile)
///  this can be simplified to:
///  = alpha^2 (byte1 - byte2)^2
/// </code>
/// </summary>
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
        if (float.IsNaN(minQuantile) || float.IsInfinity(minQuantile) || float.IsNaN(maxQuantile) || float.IsInfinity(maxQuantile))
        {
            throw new InvalidOperationException("Scalar quantizer does not support infinite or NaN values");
        }

        if (Asserts.Enabled && !(maxQuantile >= minQuantile))
            throw new InvalidOperationException("maxQuantile>=minQuantile");
        if (Asserts.Enabled && !(bits > 0 && bits <= 8))
            throw new InvalidOperationException("bits>0&&bits<=8");
        this.bits = bits;
        float divisor = (float)((1 << bits) - 1);
        if (minQuantile == maxQuantile)
        {
            // avoid divide-by-zero with an arbitrary but plausible choice (leads to alpha = scale = 1)
            this.minQuantile = minQuantile - divisor;
            this.maxQuantile = maxQuantile + divisor;
        }
        else
        {
            this.minQuantile = minQuantile;
            this.maxQuantile = maxQuantile;
        }

        this.scale = divisor / (this.maxQuantile - this.minQuantile);
        this.alpha = (this.maxQuantile - this.minQuantile) / divisor;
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
        if (Asserts.Enabled && !(src.Length == dest.Length))
            throw new InvalidOperationException("src.length==dest.length");
        if (Asserts.Enabled && !(similarityFunction != VectorSimilarityFunction.COSINE || VectorUtil.IsUnitVector(src)))
            throw new InvalidOperationException("similarityFunction!=VectorSimilarityFunction.COSINE||VectorUtil.IsUnitVector(src)");
        float correction = VectorUtil.MinMaxScalarQuantize(src, dest, scale, alpha, minQuantile, maxQuantile);
        if (similarityFunction.Equals(VectorSimilarityFunction.EUCLIDEAN))
        {
            return 0;
        }

        return correction;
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

        return VectorUtil.RecalculateOffset(quantizedVector, oldQuantizer.alpha, oldQuantizer.minQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    /// <summary>
    /// Dequantize a byte vector into a float vector
    /// </summary>
    /// <param name = "src">the source vector</param>
    /// <param name = "dest">the destination vector</param>
    public virtual void DeQuantize(byte[] src, float[] dest)
    {
        if (Asserts.Enabled && !(src.Length == dest.Length))
            throw new InvalidOperationException("src.length==dest.length");
        for (int i = 0; i < src.Length; i++)
        {
            dest[i] = (alpha * (uint)src[i]) + minQuantile;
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
        return "ScalarQuantizer{" + "minQuantile=" + JavaText.Format(minQuantile) + ", maxQuantile=" + JavaText.Format(maxQuantile) + ", bits=" + bits + '}';
    }

    private static readonly Random random = new Random(42);
    private static int[] ReservoirSampleIndices(int numFloatVecs, int sampleSize)
    {
        int[] vectorsToTake = IntStream.Range(0, sampleSize).ToArray();
        for (int i = sampleSize; i < numFloatVecs; i++)
        {
            int j = random.Next(i + 1);
            if (j < sampleSize)
            {
                vectorsToTake[j] = i;
            }
        }

        Arrays.Sort(vectorsToTake);
        return vectorsToTake;
    }

    /// <summary>
    /// This will read the float vector values and calculate the quantiles. If the number of float
    /// vectors is less than <see cref="SCALAR_QUANTIZATION_SAMPLE_SIZE"/> then all the values will be read
    /// and the quantiles calculated. If the number of float vectors is greater than <see cref="SCALAR_QUANTIZATION_SAMPLE_SIZE"/> then a random sample of <see cref="SCALAR_QUANTIZATION_SAMPLE_SIZE"/> will be read and the quantiles calculated.
    /// </summary>
    /// <param name="floatVectorValues">the float vector values from which to calculate the quantiles</param>
    /// <param name="confidenceInterval">the confidence interval used to calculate the quantiles</param>
    /// <param name="totalVectorCount">the total number of live float vectors in the index. This is vital for
    ///     accounting for deleted documents when calculating the quantiles.</param>
    /// <param name="bits">the number of bits to use for quantization</param>
    /// <returns>A new <see cref="ScalarQuantizer"/> instance</returns>
    /// <exception cref="IOException">if there is an error reading the float vector values</exception>
    public static ScalarQuantizer FromVectors(FloatVectorValues floatVectorValues, float confidenceInterval, int totalVectorCount, byte bits)
    {
        return FromVectors(floatVectorValues, confidenceInterval, totalVectorCount, bits, SCALAR_QUANTIZATION_SAMPLE_SIZE);
    }

    internal static ScalarQuantizer FromVectors(FloatVectorValues floatVectorValues, float confidenceInterval, int totalVectorCount, byte bits, int quantizationSampleSize)
    {
        if (Asserts.Enabled && !(0.9F <= confidenceInterval && confidenceInterval <= 1F))
            throw new InvalidOperationException("0.9F<=confidenceInterval&&confidenceInterval<=1F");
        if (Asserts.Enabled && !(quantizationSampleSize > SCRATCH_SIZE))
            throw new InvalidOperationException("quantizationSampleSize>SCRATCH_SIZE");
        if (totalVectorCount == 0)
        {
            return new ScalarQuantizer(0F, 0F, bits);
        }

        KnnVectorValues.DocIndexIterator iterator = floatVectorValues.GetEnumerator();
        if (confidenceInterval == 1F)
        {
            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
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
            return new ScalarQuantizer((float)lowerSum[0] / count, (float)upperSum[0] / count, bits);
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

            if (Asserts.Enabled && !(iterator.DocID() != NO_MORE_DOCS))
                throw new InvalidOperationException("iterator.DocID()!=NO_MORE_DOCS");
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

        return new ScalarQuantizer((float)lowerSum[0] / count, (float)upperSum[0] / count, bits);
    }

    public static ScalarQuantizer FromVectorsAutoInterval(FloatVectorValues floatVectorValues, VectorSimilarityFunction function, int totalVectorCount, byte bits)
    {
        if (Asserts.Enabled && !(function != VectorSimilarityFunction.COSINE))
            throw new InvalidOperationException("function!=VectorSimilarityFunction.COSINE");
        if (totalVectorCount == 0)
        {
            return new ScalarQuantizer(0F, 0F, bits);
        }

        int sampleSize = Math.Min(totalVectorCount, 1000);
        float[] quantileGatheringScratch = new float[floatVectorValues.Dimension() * Math.Min(SCRATCH_SIZE, totalVectorCount)];
        int count = 0;
        double[] upperSum = new double[2];
        double[] lowerSum = new double[2];
        IList<float[]> sampledDocs = new List<float[]>(sampleSize);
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
            int docidx = 0;
            foreach (int i in vectorsToTake)
            {
                while (index <= i)
                {
                    // We cannot use `advance(docId)` as MergedVectorValues does not support it
                    iterator.NextDoc();
                    index++;
                }

                if (Asserts.Enabled && !(iterator.DocID() != NO_MORE_DOCS))
                    throw new InvalidOperationException("iterator.DocID()!=NO_MORE_DOCS");
                GatherSample(floatVectorValues.VectorValue(iterator.Index()), quantileGatheringScratch, sampledDocs, docidx);
                docidx++;
                if (docidx == SCRATCH_SIZE)
                {
                    ExtractQuantiles(confidenceIntervals, quantileGatheringScratch, upperSum, lowerSum);
                    count++;
                    docidx = 0;
                }
            }
        }

        // Here we gather the upper and lower bounds for the quantile grid search
        float al = (float)lowerSum[1] / count;
        float bu = (float)upperSum[1] / count;
        float au = (float)lowerSum[0] / count;
        float bl = (float)upperSum[0] / count;
        if (float.IsNaN(al) || float.IsInfinity(al) || float.IsNaN(au) || float.IsInfinity(au) || float.IsNaN(bl) || float.IsInfinity(bl) || float.IsNaN(bu) || float.IsInfinity(bu))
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
        if (Asserts.Enabled && !(confidenceIntervals.Length == upperSum.Length && confidenceIntervals.Length == lowerSum.Length))
            throw new InvalidOperationException("confidenceIntervals.length==upperSum.length&&confidenceIntervals.length==lowerSum.length");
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
        double maxCorr = double.NegativeInfinity;
        float bestLower = 0F;
        float bestUpper = 0F;
        ScoreErrorCorrelator scoreErrorCorrelator = new ScoreErrorCorrelator(function, nearestNeighbors, vectors, bits);
        // first do a coarse grained search to find the initial best candidate pair
        int bestQuandrantLower = 0;
        int bestQuandrantUpper = 0;
        for (int i = 0; i < lowerCandidates.Length; i += 4)
        {
            float lower = lowerCandidates[i];
            if (float.IsNaN(lower) || float.IsInfinity(lower))
            {
                if (Asserts.Enabled && !false)
                    throw new InvalidOperationException("Lower candidate is NaN or infinite");
                continue;
            }

            for (int j = 0; j < upperCandidates.Length; j += 4)
            {
                float upper = upperCandidates[j];
                if (float.IsNaN(upper) || float.IsInfinity(upper))
                {
                    if (Asserts.Enabled && !false)
                        throw new InvalidOperationException("Upper candidate is NaN or infinite");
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
                if (float.IsNaN(lower) || float.IsInfinity(lower) || float.IsNaN(upper) || float.IsInfinity(upper))
                {
                    if (Asserts.Enabled && !false)
                        throw new InvalidOperationException("Lower or upper candidate is NaN or infinite");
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
        IList<HitQueue> queues = new List<HitQueue>(vectors.Count);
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
        IList<ScoreDocsAndScoreVariance> result = new List<ScoreDocsAndScoreVariance>(vectors.Count);
        OnlineMeanAndVar meanAndVar = new OnlineMeanAndVar();
        for (int i = 0; i < vectors.Count; i++)
        {
            HitQueue queue = queues[i];
            ScoreDoc[] scoreDocs = new ScoreDoc[queue.Size()];
            for (int j = queue.Size() - 1; j >= 0; j--)
            {
                scoreDocs[j] = queue.Pop();
                if (Asserts.Enabled && !(scoreDocs[j] != null))
                    throw new InvalidOperationException("scoreDocs[j]!=null");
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
        if (Asserts.Enabled && !(arr.Length > 0))
            throw new InvalidOperationException("arr.length>0");
        // If we have 1 or 2 values, we can't calculate the quantiles, simply return the min and max
        if (arr.Length <= 2)
        {
            Arrays.Sort(arr);
            return new float[]
            {
                arr[0],
                arr[arr.Length - 1]
            };
        }

        int selectorIndex = (int)(arr.Length * (1F - confidenceInterval) / 2F + 0.5F);
        if (selectorIndex > 0)
        {
            Selector selector = new FloatSelector(arr);
            selector.Select(0, arr.Length, arr.Length - selectorIndex);
            selector.Select(0, arr.Length - selectorIndex, selectorIndex);
        }

        float min = float.PositiveInfinity;
        float max = float.NegativeInfinity;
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
        internal float pivot = float.NaN;
        private readonly float[] arr;
        internal FloatSelector(float[] arr)
        {
            this.arr = arr;
        }

        public override void SetPivot(int i)
        {
            pivot = arr[i];
        }

        public override int ComparePivot(int j)
        {
            return FloatUtils.Compare(pivot, arr[j]);
        }

        public override void Swap(int i, int j)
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
        internal double mean = 0.0;
        private double var = 0.0d;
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
            return (float)(var / (n - 1));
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
            IScalarQuantizedVectorSimilarity scalarQuantizedVectorSimilarity = IScalarQuantizedVectorSimilarity.FromVectorSimilarity(function, quantizer.GetConstantMultiplier(), quantizer.bits);
            for (int i = 0; i < nearestNeighbors.Count; i++)
            {
                float queryCorrection = quantizer.Quantize(vectors[i], query, function);
                ScoreDocsAndScoreVariance scoreDocsAndScoreVariance = nearestNeighbors[i];
                ScoreDoc[] scoreDocs = scoreDocsAndScoreVariance.scoreDocs;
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

            return double.IsNaN(corr.mean) ? 0.0 : corr.mean;
        }
    }
}
