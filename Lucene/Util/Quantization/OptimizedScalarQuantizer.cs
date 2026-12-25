using Lucene.Index;

namespace Lucene.Util.Quantization;

/// <summary>
/// <para>
/// This is a scalar quantizer that optimizes the quantization intervals for a given vector. This is
/// done by optimizing the quantiles of the vector centered on a provided centroid. The optimization
/// is done by minimizing the quantization loss via coordinate descent.
/// </para>
/// <para>
/// Local vector quantization parameters was originally proposed with LVQ in <see href="https://arxiv.org/abs/2304.04759">Similarity search in the blink of an eye with compressed
/// indices</see> This technique builds on LVQ, but instead of taking the min/max values, a grid search
/// over the centered vector is done to find the optimal quantization intervals, taking into account
/// anisotropic loss.
/// </para>
/// <para>
/// Anisotropic loss is first discussed in depth by <see href="https://arxiv.org/abs/1908.10396">Accelerating Large-Scale Inference with Anisotropic
/// Vector Quantization</see> by Ruiqi Guo, et al.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class OptimizedScalarQuantizer
{
    // The initial interval is set to the minimum MSE grid for each number of bits
    // these starting points are derived from the optimal MSE grid for a uniform distribution
    internal static readonly float[][] MinimumMseGrid = new float[][]
    {
        new[]
        {
            -0.798F,
            0.798F
        },
        new[]
        {
            -1.493F,
            1.493F
        },
        new[]
        {
            -2.051F,
            2.051F
        },
        new[]
        {
            -2.514F,
            2.514F
        },
        new[]
        {
            -2.916F,
            2.916F
        },
        new[]
        {
            -3.278F,
            3.278F
        },
        new[]
        {
            -3.611F,
            3.611F
        },
        new[]
        {
            -3.922F,
            3.922F
        }
    };
    // the default lambda value
    private static readonly float DefaultLambda = 0.1F;
    // the default optimization iterations allowed
    private static readonly int DefaultIters = 5;
    private readonly VectorSimilarityFunction similarityFunction;
    // This determines how much emphasis we place on quantization errors perpendicular to the
    // embedding
    // as opposed to parallel to it.
    // The smaller the value the more we will allow the overall error to increase if it allows us to
    // reduce error parallel to the vector.
    // Parallel errors are important for nearest neighbor queries because the closest document vectors
    // tend to be parallel to the query
    private readonly float lambda;
    // the number of iterations to optimize the quantization intervals
    private readonly int iters;
    /// <summary>
    /// Create a new scalar quantizer with the given similarity function, lambda, and number of
    /// iterations.
    /// </summary>
    /// <param name = "similarityFunction">similarity function to use</param>
    /// <param name = "lambda">lambda value to use</param>
    /// <param name = "iters">number of iterations to use</param>
    public OptimizedScalarQuantizer(VectorSimilarityFunction similarityFunction, float lambda, int iters)
    {
        this.similarityFunction = similarityFunction;
        this.lambda = lambda;
        this.iters = iters;
    }

    /// <summary>
    /// Create a new scalar quantizer with the default lambda and number of iterations.
    /// </summary>
    /// <param name = "similarityFunction">similarity function to use</param>
    public OptimizedScalarQuantizer(VectorSimilarityFunction similarityFunction) : this(similarityFunction, DefaultLambda, DefaultIters)
    {
    }

    /// <summary>
    /// Quantization result containing the lower and upper interval bounds, the additional correction
    /// </summary>
    /// <param name = "lowerInterval">the lower interval bound</param>
    /// <param name = "upperInterval">the upper interval bound</param>
    /// <param name = "additionalCorrection">the additional correction</param>
    /// <param name = "quantizedComponentSum">the sum of the quantized components</param>
    public record QuantizationResult(float lowerInterval, float upperInterval, float additionalCorrection, int quantizedComponentSum)
    {
    }

    /// <summary>
    /// Quantize the vector to the multiple bit levels.
    /// </summary>
    /// <param name = "vector">raw vector</param>
    /// <param name = "destinations">array of destinations to store the quantized vector</param>
    /// <param name = "bits">array of bits to quantize the vector</param>
    /// <param name = "centroid">centroid to center the vector</param>
    /// <returns>array of quantization results</returns>
    public virtual QuantizationResult[] MultiScalarQuantize(float[] vector, byte[][] destinations, byte[] bits, float[] centroid)
    {
        if (Asserts.Enabled && !(similarityFunction != VectorSimilarityFunction.Cosine || VectorUtil.IsUnitVector(vector)))
            throw new InvalidOperationException("similarityFunction!=COSINE||VectorUtil.IsUnitVector(vector)");
        if (Asserts.Enabled && !(similarityFunction != VectorSimilarityFunction.Cosine || VectorUtil.IsUnitVector(centroid)))
            throw new InvalidOperationException("similarityFunction!=COSINE||VectorUtil.IsUnitVector(centroid)");
        if (Asserts.Enabled && !(bits.Length == destinations.Length))
            throw new InvalidOperationException("bits.length==destinations.length");
        float[] intervalScratch = new float[2];
        double vecMean = 0;
        double vecVar = 0;
        float norm2 = 0;
        float centroidDot = 0;
        float min = float.MaxValue;
        float max = -float.MaxValue;
        for (int i = 0; i < vector.Length; ++i)
        {
            if (similarityFunction != VectorSimilarityFunction.Euclidean)
            {
                centroidDot += vector[i] * centroid[i];
            }

            vector[i] = vector[i] - centroid[i];
            min = Math.Min(min, vector[i]);
            max = Math.Max(max, vector[i]);
            norm2 += (vector[i] * vector[i]);
            double delta = vector[i] - vecMean;
            vecMean += delta / (i + 1);
            vecVar += delta * (vector[i] - vecMean);
        }

        vecVar /= vector.Length;
        double vecStd = Math.Sqrt(vecVar);
        QuantizationResult[] results = new QuantizationResult[bits.Length];
        for (int i = 0; i < bits.Length; ++i)
        {
            if (Asserts.Enabled && !(bits[i] > 0 && bits[i] <= 8))
                throw new InvalidOperationException("bits[i]>0&&bits[i]<=8");
            int points = (1 << bits[i]);
            // Linearly scale the interval to the standard deviation of the vector, ensuring we are within
            // the min/max bounds
            intervalScratch[0] = (float)Clamp(MinimumMseGrid[bits[i] - 1][0] * vecStd + vecMean, min, max);
            intervalScratch[1] = (float)Clamp(MinimumMseGrid[bits[i] - 1][1] * vecStd + vecMean, min, max);
            OptimizeIntervals(intervalScratch, vector, norm2, points);
            float nSteps = ((1 << bits[i]) - 1);
            float a = intervalScratch[0];
            float b = intervalScratch[1];
            float step = (b - a) / nSteps;
            int sumQuery = 0;
            // Now we have the optimized intervals, quantize the vector
            for (int h = 0; h < vector.Length; h++)
            {
                float xi = (float)Clamp(vector[h], a, b);
                int assignment = (int)MathUtils.Round((xi - a) / step);
                sumQuery += assignment;
                destinations[i][h] = (byte)assignment;
            }

            results[i] = new QuantizationResult(intervalScratch[0], intervalScratch[1], similarityFunction == VectorSimilarityFunction.Euclidean ? norm2 : centroidDot, sumQuery);
        }

        return results;
    }

    /// <summary>
    /// Quantize the vector to the given bit level.
    /// </summary>
    /// <param name = "vector">raw vector</param>
    /// <param name = "destination">destination to store the quantized vector</param>
    /// <param name = "bits">number of bits to quantize the vector</param>
    /// <param name = "centroid">centroid to center the vector</param>
    /// <returns>quantization result</returns>
    public virtual QuantizationResult ScalarQuantize(float[] vector, byte[] destination, byte bits, float[] centroid)
    {
        if (Asserts.Enabled && !(similarityFunction != VectorSimilarityFunction.Cosine || VectorUtil.IsUnitVector(vector)))
            throw new InvalidOperationException("similarityFunction!=COSINE||VectorUtil.IsUnitVector(vector)");
        if (Asserts.Enabled && !(similarityFunction != VectorSimilarityFunction.Cosine || VectorUtil.IsUnitVector(centroid)))
            throw new InvalidOperationException("similarityFunction!=COSINE||VectorUtil.IsUnitVector(centroid)");
        if (Asserts.Enabled && !(vector.Length <= destination.Length))
            throw new InvalidOperationException("vector.length<=destination.length");
        if (Asserts.Enabled && !(bits > 0 && bits <= 8))
            throw new InvalidOperationException("bits>0&&bits<=8");
        float[] intervalScratch = new float[2];
        int points = 1 << bits;
        double vecMean = 0;
        double vecVar = 0;
        float norm2 = 0;
        float centroidDot = 0;
        float min = float.MaxValue;
        float max = -float.MaxValue;
        for (int i = 0; i < vector.Length; ++i)
        {
            if (similarityFunction != VectorSimilarityFunction.Euclidean)
            {
                centroidDot += vector[i] * centroid[i];
            }

            vector[i] = vector[i] - centroid[i];
            min = Math.Min(min, vector[i]);
            max = Math.Max(max, vector[i]);
            norm2 += (vector[i] * vector[i]);
            double delta = vector[i] - vecMean;
            vecMean += delta / (i + 1);
            vecVar += delta * (vector[i] - vecMean);
        }

        vecVar /= vector.Length;
        double vecStd = Math.Sqrt(vecVar);
        // Linearly scale the interval to the standard deviation of the vector, ensuring we are within
        // the min/max bounds
        intervalScratch[0] = (float)Clamp(MinimumMseGrid[bits - 1][0] * vecStd + vecMean, min, max);
        intervalScratch[1] = (float)Clamp(MinimumMseGrid[bits - 1][1] * vecStd + vecMean, min, max);
        OptimizeIntervals(intervalScratch, vector, norm2, points);
        float nSteps = ((1 << bits) - 1);
        // Now we have the optimized intervals, quantize the vector
        float a = intervalScratch[0];
        float b = intervalScratch[1];
        float step = (b - a) / nSteps;
        int sumQuery = 0;
        for (int h = 0; h < vector.Length; h++)
        {
            float xi = (float)Clamp(vector[h], a, b);
            int assignment = (int)MathUtils.Round((xi - a) / step);
            sumQuery += assignment;
            destination[h] = (byte)assignment;
        }

        return new QuantizationResult(intervalScratch[0], intervalScratch[1], similarityFunction == VectorSimilarityFunction.Euclidean ? norm2 : centroidDot, sumQuery);
    }

    /// <summary>
    /// <para>
    /// Dequantizes a quantized byte vector back to float values.
    /// </para>
    /// <para>
    /// This method reconstructs float vectors from their quantized byte representation using linear
    /// interpolation between the corrective range [a, b] and adding back the centroid offset.
    /// </para>
    /// </summary>
    /// <param name="quantized">the quantized byte vector to dequantize</param>
    /// <param name="dequantized">the output array to store dequantized float values</param>
    /// <param name="bits">the number of bits used for quantization</param>
    /// <param name="lowerInterval">lower value of quantization range</param>
    /// <param name="upperInterval">upper value of quantization range</param>
    /// <param name="centroid">the centroid vector that was subtracted during quantization</param>
    /// <returns>the dequantized float array (same as dequantized parameter)</returns>
    public static float[] DeQuantize(byte[] quantized, float[] dequantized, byte bits, float lowerInterval, float upperInterval, float[] centroid)
    {
        int nSteps = (1 << bits) - 1;
        double step = (upperInterval - lowerInterval) / nSteps;
        for (int h = 0; h < quantized.Length; h++)
        {
            double xi = (double)(quantized[h] & 0xFF) * step + lowerInterval;
            dequantized[h] = (float)(xi + centroid[h]);
        }

        return dequantized;
    }

    /// <summary>
    /// <para>
    /// Dequantizes a quantized byte vector back to float16 values.
    /// </para>
    /// <para>
    /// Behaves as <see cref="DeQuantize(byte[], float[], byte, float, float, float[])"/>, narrowing each
    /// reconstructed value to float16.
    /// </para>
    /// </summary>
    /// <param name="quantized">the quantized byte vector to dequantize</param>
    /// <param name="dequantized">the output array to store dequantized float16 bit patterns</param>
    /// <param name="bits">the number of bits used for quantization</param>
    /// <param name="lowerInterval">lower value of quantization range</param>
    /// <param name="upperInterval">upper value of quantization range</param>
    /// <param name="centroid">the centroid vector that was subtracted during quantization</param>
    /// <returns>the dequantized float16 array (same as dequantized parameter)</returns>
    public static short[] DeQuantize(byte[] quantized, short[] dequantized, byte bits, float lowerInterval, float upperInterval, float[] centroid)
    {
        int nSteps = (1 << bits) - 1;
        double step = (upperInterval - lowerInterval) / nSteps;
        for (int h = 0; h < quantized.Length; h++)
        {
            double xi = (double)(quantized[h] & 0xFF) * step + lowerInterval;
            dequantized[h] = FloatUtils.FloatToFloat16((float)(xi + centroid[h]));
        }

        return dequantized;
    }

    /// <summary>
    /// Compute the loss of the vector given the interval. Effectively, we are computing the MSE of a
    /// dequantized vector with the raw vector.
    /// </summary>
    /// <param name = "vector">raw vector</param>
    /// <param name = "interval">interval to quantize the vector</param>
    /// <param name = "points">number of quantization points</param>
    /// <param name = "norm2">squared norm of the vector</param>
    /// <returns>the loss</returns>
    private double Loss(float[] vector, float[] interval, int points, float norm2)
    {
        double a = interval[0];
        double b = interval[1];
        double step = ((b - a) / (points - 1.0F));
        double stepInv = 1.0 / step;
        double xe = 0.0;
        double e = 0.0;
        foreach (double xi in vector)
        {
            // this is quantizing and then dequantizing the vector
            double xiq = (a + step * MathUtils.Round((Clamp(xi, a, b) - a) * stepInv));
            // how much does the de-quantized value differ from the original value
            xe += xi * (xi - xiq);
            e += (xi - xiq) * (xi - xiq);
        }

        return (1.0 - lambda) * xe * xe / norm2 + lambda * e;
    }

    /// <summary>
    /// Optimize the quantization interval for the given vector. This is done via a coordinate descent
    /// trying to minimize the quantization loss. Note, the loss is not always guaranteed to decrease,
    /// so we have a maximum number of iterations and will exit early if the loss increases.
    /// </summary>
    /// <param name = "initInterval">initial interval, the optimized interval will be stored here</param>
    /// <param name = "vector">raw vector</param>
    /// <param name = "norm2">squared norm of the vector</param>
    /// <param name = "points">number of quantization points</param>
    private void OptimizeIntervals(float[] initInterval, float[] vector, float norm2, int points)
    {
        double initialLoss = Loss(vector, initInterval, points, norm2);
        float scale = (1.0F - lambda) / norm2;
        if (float.IsFinite(scale) == false)
        {
            return;
        }

        for (int i = 0; i < iters; ++i)
        {
            float a = initInterval[0];
            float b = initInterval[1];
            float stepInv = (points - 1.0F) / (b - a);
            // calculate the grid points for coordinate descent
            double daa = 0;
            double dab = 0;
            double dbb = 0;
            double dax = 0;
            double dbx = 0;
            foreach (float xi in vector)
            {
                float k = (float)MathUtils.Round((Clamp(xi, a, b) - a) * stepInv);
                float s = k / (points - 1);
                daa += (1.0 - s) * (1.0 - s);
                dab += (1.0 - s) * s;
                dbb += s * s;
                dax += xi * (1.0 - s);
                dbx += xi * s;
            }

            double m0 = scale * dax * dax + lambda * daa;
            double m1 = scale * dax * dbx + lambda * dab;
            double m2 = scale * dbx * dbx + lambda * dbb;
            // its possible that the determinant is 0, in which case we can't update the interval
            double det = m0 * m2 - m1 * m1;
            if (det == 0)
            {
                return;
            }

            float aOpt = (float)((m2 * dax - m1 * dbx) / det);
            float bOpt = (float)((m0 * dbx - m1 * dax) / det);
            // If there is no change in the interval, we can stop
            if (Math.Abs(initInterval[0] - aOpt) < 1E-8 && Math.Abs(initInterval[1] - bOpt) < 1E-8)
            {
                return;
            }

            double newLoss = Loss(vector, new float[] { aOpt, bOpt }, points, norm2);
            // If the new loss is worse, don't update the interval and exit
            // This optimization, unlike kMeans, does not always converge to better loss
            // So exit if we are getting worse
            if (newLoss > initialLoss)
            {
                return;
            }

            // Update the interval and go again
            initInterval[0] = aOpt;
            initInterval[1] = bOpt;
            initialLoss = newLoss;
        }
    }

    public static int Discretize(int value, int bucket)
    {
        return ((value + (bucket - 1)) / bucket) * bucket;
    }

    /// <summary>
    /// <para>
    /// Transpose the query vector into a byte array allowing for efficient bitwise operations with the
    /// index bit vectors. The idea here is to organize the query vector bits such that the first bit
    /// of every dimension is in the first set dimensions bits, or (dimensions/8) bytes. The second,
    /// third, and fourth bits are in the second, third, and fourth set of dimensions bits,
    /// respectively. This allows for direct bitwise comparisons with the stored index vectors through
    /// summing the bitwise results with the relative required bit shifts.
    /// </para>
    /// <para>
    /// This bit decomposition for fast bitwise SIMD operations was first proposed in:
    /// </para>
    /// <code>
    ///   Gao, Jianyang, and Cheng Long. "RaBitQ: Quantizing High-
    ///   Dimensional Vectors with a Theoretical Error Bound for Approximate Nearest Neighbor Search."
    ///   Proceedings of the ACM on Management of Data 2, no. 3 (2024): 1-27.
    /// </code>
    /// </summary>
    /// <param name="q">the query vector, assumed to be half-byte quantized with values between 0 and 15</param>
    /// <param name="quantQueryByte">the byte array to store the transposed query vector</param>
    public static void TransposeHalfByte(byte[] q, byte[] quantQueryByte)
    {
        for (int i = 0; i < q.Length;)
        {
            if (Asserts.Enabled && !(q[i] >= 0 && q[i] <= 15))
                throw new InvalidOperationException("q[i]>=0&&q[i]<=15");
            int lowerByte = 0;
            int lowerMiddleByte = 0;
            int upperMiddleByte = 0;
            int upperByte = 0;
            for (int j = 7; j >= 0 && i < q.Length; j--)
            {
                lowerByte |= (q[i] & 1) << j;
                lowerMiddleByte |= ((q[i] >> 1) & 1) << j;
                upperMiddleByte |= ((q[i] >> 2) & 1) << j;
                upperByte |= ((q[i] >> 3) & 1) << j;
                i++;
            }

            int index = ((i + 7) / 8) - 1;
            quantQueryByte[index] = (byte)lowerByte;
            quantQueryByte[index + quantQueryByte.Length / 4] = (byte)lowerMiddleByte;
            quantQueryByte[index + quantQueryByte.Length / 2] = (byte)upperMiddleByte;
            quantQueryByte[index + 3 * quantQueryByte.Length / 4] = (byte)upperByte;
        }
    }

    /// <summary>
    /// Pack the vector as a binary array.
    /// </summary>
    /// <param name = "vector">the vector to pack</param>
    /// <param name = "packed">the packed vector</param>
    public static void PackAsBinary(byte[] vector, byte[] packed)
    {
        for (int i = 0; i < vector.Length;)
        {
            byte result = 0;
            for (int j = 7; j >= 0 && i < vector.Length; j--)
            {
                if (Asserts.Enabled && !(vector[i] == 0 || vector[i] == 1))
                    throw new InvalidOperationException("vector[i]==0||vector[i]==1");
                result |= (byte)((vector[i] & 1) << j);
                ++i;
            }

            int index = ((i + 7) / 8) - 1;
            if (Asserts.Enabled && !(index < packed.Length))
                throw new InvalidOperationException("index<packed.length");
            packed[index] = result;
        }
    }

    /// <summary>
    /// Unpack a binary array back to a vector.
    /// </summary>
    /// <param name = "packed">the packed binary array</param>
    /// <param name = "vector">the unpacked vector (each byte will be 0 or 1)</param>
    public static void UnpackBinary(byte[] packed, byte[] vector)
    {
        int vectorIndex = 0;
        for (int packedIndex = 0; packedIndex < packed.Length && vectorIndex < vector.Length; packedIndex++)
        {
            byte packedByte = packed[packedIndex];
            for (int j = 7; j >= 0 && vectorIndex < vector.Length; j--)
            {
                vector[vectorIndex] = (byte)((packedByte >> j) & 1);
                vectorIndex++;
            }
        }
    }

    /// <summary>
    /// Transpose a 2-bit (dibit) quantized vector into a byte array for efficient bitwise operations.
    /// The result has 2 stripes: similar to <see cref="TransposeHalfByte"/>, but only for 2 bits
    /// </summary>
    /// <param name="vector">the 2-bit quantized vector (values 0-3)</param>
    /// <param name="packed">the byte array to store the transposed vector</param>
    public static void TransposeDibit(byte[] vector, byte[] packed)
    {
        int limit = vector.Length - 7;
        int i = 0;
        int index = 0;
        for (; i < limit; i += 8, index++)
        {
            int lowerByteL = (vector[i] & 1) << 7 | (vector[i + 1] & 1) << 6 | (vector[i + 2] & 1) << 5 | (vector[i + 3] & 1) << 4 | (vector[i + 4] & 1) << 3 | (vector[i + 5] & 1) << 2 | (vector[i + 6] & 1) << 1 | (vector[i + 7] & 1);
            int upperByteL = ((vector[i] >> 1) & 1) << 7 | ((vector[i + 1] >> 1) & 1) << 6 | ((vector[i + 2] >> 1) & 1) << 5 | ((vector[i + 3] >> 1) & 1) << 4 | ((vector[i + 4] >> 1) & 1) << 3 | ((vector[i + 5] >> 1) & 1) << 2 | ((vector[i + 6] >> 1) & 1) << 1 | ((vector[i + 7] >> 1) & 1);
            packed[index] = (byte)lowerByteL;
            packed[index + packed.Length / 2] = (byte)upperByteL;
        }

        if (i == vector.Length)
        {
            return;
        }

        int lowerByte = 0;
        int upperByte = 0;
        for (int j = 7; i < vector.Length; j--, i++)
        {
            if (Asserts.Enabled && !(vector[i] >= 0 && vector[i] <= 3))
                throw new InvalidOperationException("vector[i]>=0&&vector[i]<=3");
            lowerByte |= (vector[i] & 1) << j;
            upperByte |= ((vector[i] >> 1) & 1) << j;
        }

        packed[index] = (byte)lowerByte;
        packed[index + packed.Length / 2] = (byte)upperByte;
    }

    /// <summary>
    /// Untranspose a packed 2-bit (dibit) vector back to its original form. This is the reverse of
    /// <see cref="TransposeDibit"/>.
    /// </summary>
    /// <param name="packed">the packed/transposed byte array</param>
    /// <param name="vector">the output vector where each byte will contain a 2-bit value (0-3)</param>
    public static void UntransposeDibit(byte[] packed, byte[] vector)
    {
        int stripeSize = packed.Length / 2;
        int limit = vector.Length - 7;
        int i = 0;
        int index = 0;
        for (; i < limit; i += 8, index++)
        {
            byte lowerByte = packed[index];
            byte upperByte = packed[index + stripeSize];
            vector[i] = (byte)(((lowerByte >> 7) & 1) | (((upperByte >> 7) & 1) << 1));
            vector[i + 1] = (byte)(((lowerByte >> 6) & 1) | (((upperByte >> 6) & 1) << 1));
            vector[i + 2] = (byte)(((lowerByte >> 5) & 1) | (((upperByte >> 5) & 1) << 1));
            vector[i + 3] = (byte)(((lowerByte >> 4) & 1) | (((upperByte >> 4) & 1) << 1));
            vector[i + 4] = (byte)(((lowerByte >> 3) & 1) | (((upperByte >> 3) & 1) << 1));
            vector[i + 5] = (byte)(((lowerByte >> 2) & 1) | (((upperByte >> 2) & 1) << 1));
            vector[i + 6] = (byte)(((lowerByte >> 1) & 1) | (((upperByte >> 1) & 1) << 1));
            vector[i + 7] = (byte)((lowerByte & 1) | ((upperByte & 1) << 1));
        }

        if (i < vector.Length)
        {
            byte lowerByte = packed[index];
            byte upperByte = packed[index + stripeSize];
            for (int j = 7; i < vector.Length; j--, i++)
            {
                vector[i] = (byte)(((lowerByte >> j) & 1) | (((upperByte >> j) & 1) << 1));
            }
        }
    }

    private static double Clamp(double x, double a, double b)
    {
        return Math.Min(Math.Max(x, a), b);
    }
}
