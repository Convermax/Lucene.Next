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

namespace Lucene.Internal.Vectorization;
public interface VectorUtilSupport
{
    /// <summary>
    /// Calculates the dot product of the given float arrays.
    /// </summary>
    float DotProduct(float[] a, float[] b);
    /// <summary>
    /// Calculates the dot product of the given short arrays used when we are using float16 vectors.
    /// </summary>
    float DotProduct(short[] a, short[] b);

    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    float Cosine(float[] v1, float[] v2);
    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    float Cosine(short[] v1, short[] v2);

    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    float SquareDistance(float[] a, float[] b);

    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    float SquareDistance(short[] a, short[] b);

    /// <summary>
    /// Returns the dot product computed over signed bytes.
    /// </summary>
    int DotProduct(byte[] a, byte[] b);
    /// <summary>
    /// Returns the dot product computed over unsigned half-bytes, both uncompressed.
    /// </summary>
    int Int4DotProduct(byte[] a, byte[] b);
    /// <summary>
    /// Returns the dot product computed over unsigned half-bytes, one compressed.
    /// </summary>
    int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed);
    /// <summary>
    /// Returns the dot product computed over unsigned half-bytes, both compressed.
    /// </summary>
    int Int4DotProductBothPacked(byte[] a, byte[] b);

    /// <summary>
    /// Unpacks a uint4 "packed" vector (two values per byte) into one value per byte: the high nibble
    /// of {@code packed[i]} lands at {@code unpacked[i]}, the low nibble at {@code
    /// unpacked[packed.length + i]}.
    /// </summary>
    void Int4Unpack(byte[] packed, byte[] unpacked);

    /// <summary>
    /// Returns the dot product computed as though the bytes were unsigned.
    /// </summary>
    int Uint8DotProduct(byte[] a, byte[] b);
    /// <summary>
    /// Returns the cosine similarity between the two byte vectors.
    /// </summary>
    float Cosine(byte[] a, byte[] b);
    /// <summary>
    /// Returns the sum of squared differences of the two byte vectors.
    /// </summary>
    int SquareDistance(byte[] a, byte[] b);
    /// <summary>
    /// Returns the sum of squared differences between two unsigned half-byte vectors, both
    /// uncompressed.
    /// </summary>
    int Int4SquareDistance(byte[] a, byte[] b);
    /// <summary>
    /// Returns the sum of squared differences between two unsigned half-byte vectors, one compressed.
    /// </summary>
    int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed);
    /// <summary>
    /// Returns the sum of squared differences between two unsigned half-byte vectors, both compressed.
    /// </summary>
    int Int4SquareDistanceBothPacked(byte[] a, byte[] b);
    /// <summary>
    /// Returns the sum of squared differences of the two unsigned byte vectors.
    /// </summary>
    int Uint8SquareDistance(byte[] a, byte[] b);
    /// <summary>
    /// Given an array {@code buffer} that is sorted between indexes {@code 0} inclusive and {@code to}
    /// exclusive, find the first array index whose value is greater than or equal to {@code target}.
    /// This index is guaranteed to be at least {@code from}. If there is no such array index, {@code
    /// to} is returned.
    /// </summary>
    int FindNextGEQ(int[] buffer, int target, int from, int to);
    /// <summary>
    /// Compute the dot product between a quantized int4 vector and a binary quantized vector. It is
    /// assumed that the int4 quantized bits are packed in the byte array in the same way as the {@link
    /// Lucene.util.quantization.OptimizedScalarQuantizer#transposeHalfByte(byte[], byte[])}
    /// and that the binary bits are packed the same way as {@link
    /// Lucene.util.quantization.OptimizedScalarQuantizer#packAsBinary(byte[], byte[])}.
    /// </summary>
    /// <param name = "int4Quantized">half byte packed int4 quantized vector</param>
    /// <param name = "binaryQuantized">byte packed binary quantized vector</param>
    /// <returns>the dot product</returns>
    long Int4BitDotProduct(byte[] int4Quantized, byte[] binaryQuantized);
    /// <summary>
    /// Compute the dot product between a quantized int4 vector and a dibit (2-bit) quantized vector.
    /// It is assumed that the int4 quantized bits are packed in the byte array in the same way as the
    /// {@link Lucene.util.quantization.OptimizedScalarQuantizer#transposeHalfByte(byte[],
    /// byte[])} and that the dibit bits are packed the same way as {@link
    /// Lucene.util.quantization.OptimizedScalarQuantizer#transposeDibit(byte[], byte[])}.
    /// </summary>
    /// <param name = "int4Quantized">half byte packed int4 quantized vector (4 stripes)</param>
    /// <param name = "dibitQuantized">dibit packed quantized vector (2 stripes)</param>
    /// <returns>the dot product</returns>
    long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized);
    /// <summary>
    /// Quantizes {@code vector}, putting the result into {@code dest}.
    /// </summary>
    /// <param name = "vector">the vector to quantize</param>
    /// <param name = "dest">the destination vector</param>
    /// <param name = "scale">the scaling factor</param>
    /// <param name = "alpha">the alpha value</param>
    /// <param name = "minQuantile">the lower quantile of the distribution</param>
    /// <param name = "maxQuantile">the upper quantile of the distribution</param>
    /// <returns>the corrective offset that needs to be applied to the score</returns>
    float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile);
    /// <summary>
    /// Recalculates the offset for {@code vector}.
    /// </summary>
    /// <param name = "vector">the vector to quantize</param>
    /// <param name = "oldAlpha">the previous alpha value</param>
    /// <param name = "oldMinQuantile">the previous lower quantile</param>
    /// <param name = "scale">the scaling factor</param>
    /// <param name = "alpha">the alpha value</param>
    /// <param name = "minQuantile">the lower quantile of the distribution</param>
    /// <param name = "maxQuantile">the upper quantile of the distribution</param>
    /// <returns>the new corrective offset</returns>
    float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile);
    /// <summary>
    /// filter both {@code docBuffer} and {@code scoreBuffer} with {@code minScoreInclusive}, each
    /// {@code docBuffer} and {@code scoreBuffer} of the same index forms a pair, pairs with score not
    /// greater than or equal to {@code minScoreInclusive} will be filtered out from the array.
    /// </summary>
    /// <param name = "docBuffer">doc buffer contains docs (or some other value forms a pair with {@code
    ///     scoreBuffer})</param>
    /// <param name = "scoreBuffer">score buffer contains scores to be compared with {@code minScoreInclusive}</param>
    /// <param name = "minScoreInclusive">minimal required score to not be filtered out</param>
    /// <param name = "upTo">where the filter should end</param>
    /// <returns>how many pairs left after filter</returns>
    int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo);
    float[] L2normalize(float[] v, bool throwOnZero);
    /// <summary>
    /// Expands a 64-element integer array into a 256-element array by extracting individual bytes.
    /// Each 32-bit integer is split into 4 bytes, expanding the array from 64 to 256 elements. Only
    /// works on arrays with exactly 256 items (64 integers expanded to 256 bytes). Vectorization is
    /// beneficial here because the block size is 256.
    /// </summary>
    void Expand8(int[] arr);
}