using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;

namespace Lucene.Util.Quantization;
public abstract class QuantizedByteVectorValues : BaseQuantizedByteVectorValues
{
    /// <summary>
    /// Allowed encodings for scalar quantization.
    /// 
    /// <p>This specifies how many bits are used per dimension and also dictates packing of dimensions
    /// into a byte stream.
    /// </summary>
    public enum ScalarEncoding
    {
        /// <summary>
        /// Each dimension is quantized to 8 bits and treated as an unsigned value.
        /// </summary>
         // /**
        //  * Each dimension is quantized to 8 bits and treated as an unsigned value.
        //  */
        UNSIGNED_BYTE,
        /// <summary>
        /// Each dimension is quantized to 4 bits two values are packed into each output byte.
        /// </summary>
         // /**
        //  * Each dimension is quantized to 4 bits two values are packed into each output byte.
        //  */
        PACKED_NIBBLE,
        /// <summary>
        /// Each dimension is quantized to 7 bits and treated as a signed value.
        /// 
        /// <p>This is intended for backwards compatibility with older iterations of scalar quantization.
        /// This setting will produce an index the same size as {@link #UNSIGNED_BYTE} but will produce
        /// less accurate vector comparisons.
        /// </summary>
         // /**
        //  * Each dimension is quantized to 7 bits and treated as a signed value.
        //  *
        //  * <p>This is intended for backwards compatibility with older iterations of scalar quantization.
        //  * This setting will produce an index the same size as {@link #UNSIGNED_BYTE} but will produce
        //  * less accurate vector comparisons.
        //  */
        SEVEN_BIT,
        /// <summary>
        /// Each dimension is quantized to a single bit and packed into bytes. During query time, the
        /// query vector is quantized to 4 bits per dimension.
        /// 
        /// <p>This is the most space efficient encoding, and will produce an index 8x smaller than
        /// {@link #UNSIGNED_BYTE}. However, this comes at the cost of accuracy.
        /// </summary>
         // /**
        //  * Each dimension is quantized to a single bit and packed into bytes. During query time, the
        //  * query vector is quantized to 4 bits per dimension.
        //  *
        //  * <p>This is the most space efficient encoding, and will produce an index 8x smaller than
        //  * {@link #UNSIGNED_BYTE}. However, this comes at the cost of accuracy.
        //  */
        SINGLE_BIT_QUERY_NIBBLE,
        /// <summary>
        /// Each dimension is quantized to 2 bits (dibit) and packed into bytes. During query time, the
        /// query vector is quantized to 4 bits per dimension.
        /// 
        /// <p>This encoding produces an index 4x smaller than {@link #UNSIGNED_BYTE}, offering a balance
        /// between the compression of {@link #SINGLE_BIT_QUERY_NIBBLE} and the accuracy of {@link
        /// #PACKED_NIBBLE}.
        /// </summary>
         // /**
        //  * Each dimension is quantized to 2 bits (dibit) and packed into bytes. During query time, the
        //  * query vector is quantized to 4 bits per dimension.
        //  *
        //  * <p>This encoding produces an index 4x smaller than {@link #UNSIGNED_BYTE}, offering a balance
        //  * between the compression of {@link #SINGLE_BIT_QUERY_NIBBLE} and the accuracy of {@link
        //  * #PACKED_NIBBLE}.
        //  */
        DIBIT_QUERY_NIBBLE
    // --------------------
    // TODO enum body members
    // public static ScalarEncoding fromNumBits(int bits) {
    //     for (ScalarEncoding encoding : values()) {
    //         if (encoding.bits == bits) {
    //             return encoding;
    //         }
    //     }
    //     throw new IllegalArgumentException("No encoding for " + bits + " bits");
    // }
    // /**
    //  * The number used to identify this encoding on the wire, rather than relying on ordinal.
    //  */
    // }
    // /**
    //  * Return the number of dimensions that can be packed into a single byte.
    //  */
    // public int getDocBitsPerDim() {
    //     return this.bitsPerDim;
    // }
    // public int getQueryBitsPerDim() {
    //     return this.queryBitsPerDim;
    // }
    // /**
    //  * Returns the encoding for the given wire number, or empty if unknown.
    //  */
    // public static Optional<ScalarEncoding> fromWireNumber(int wireNumber) {
    //     for (ScalarEncoding encoding : values()) {
    //         if (encoding.wireNumber == wireNumber) {
    //             return Optional.of(encoding);
    //         }
    //     }
    //     return Optional.empty();
    // }
    // --------------------
    }

    /// <summary>
    /// Retrieve the corrective terms for the given vector ordinal. For the dot-product family of
    /// distances, the corrective terms are, in order
    /// 
    /// <ul>
    ///   <li>the lower optimized interval
    ///   <li>the upper optimized interval
    ///   <li>the dot-product of the non-centered vector with the centroid
    ///   <li>the sum of quantized components
    /// </ul>
    /// 
    /// For euclidean:
    /// 
    /// <ul>
    ///   <li>the lower optimized interval
    ///   <li>the upper optimized interval
    ///   <li>the l2norm of the centered vector
    ///   <li>the sum of quantized components
    /// </ul>
    /// </summary>
    /// <param name = "vectorOrd">the vector ordinal</param>
    /// <returns>the corrective terms</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract OptimizedScalarQuantizer.QuantizationResult GetCorrectiveTerms(int vectorOrd);
    /// <summary>
    /// </summary>
    /// <returns>the quantizer used to quantize the vectors</returns>
    public abstract OptimizedScalarQuantizer GetQuantizer();
    /// <summary>
    /// </summary>
    /// <returns>the scalar encoding used to pack the stored vectors.</returns>
    public abstract ScalarEncoding GetScalarEncoding();
    /// <summary>
    /// </summary>
    /// <returns>the centroid used to center the vectors prior to quantization</returns>
    public abstract float[] GetCentroid();
    /// <summary>
    /// </summary>
    /// <returns>the dot product of the centroid.</returns>
    public abstract float GetCentroidDP();
    public abstract override QuantizedByteVectorValues Copy();
}

public  static class ScalarEncodingUtils
{
    record ScalarEncodingInfo(int wireNumber, byte bits, int bitsPerDim, byte queryBits, int queryBitsPerDim)
    {
        public ScalarEncodingInfo(int wireNumber, byte bits, int bitsPerDim) : this(wireNumber, bits, bitsPerDim, bits, bitsPerDim)
        {

        }
    }
    static Dictionary<ScalarEncoding, ScalarEncodingInfo> Map = new()
    {
        { UNSIGNED_BYTE, new ScalarEncodingInfo(0, (byte) 8, 8) },
        { PACKED_NIBBLE, new ScalarEncodingInfo(1, (byte) 4, 4) },
        { SEVEN_BIT, new ScalarEncodingInfo(2, (byte) 7, 8) },
        { SINGLE_BIT_QUERY_NIBBLE, new ScalarEncodingInfo(3, (byte) 1, 1, (byte) 4, 4) },
        { DIBIT_QUERY_NIBBLE, new ScalarEncodingInfo(4, (byte) 2, 2, (byte) 4, 4) }
    };
    
    public static byte GetBits(this ScalarEncoding enc)
    {
        return Map[enc].bits;
    }

    public static byte GetQueryBits(this ScalarEncoding enc)
    {
        return Map[enc].queryBits;
    }
    public static bool IsAsymmetric(this ScalarEncoding enc)
    {
        return Map[enc].bits != Map[enc].queryBits;
    }
    public static int GetWireNumber(this ScalarEncoding enc)
    {
        return Map[enc].wireNumber;
    }
    public static int GetDiscreteDimensions(this ScalarEncoding enc, int dimensions)
    {
        if (enc == ScalarEncoding.DIBIT_QUERY_NIBBLE)
        {
            int queryDiscretized = (dimensions * 4 + 7) / 8 * 8 / 4;
            // we want to force dibit packing to byte boundaries assuming single bit striping
            // so we discretize to the same as single bit encoding
            int docDiscretized = (dimensions + 7) / 8 * 8;
            int maxDiscretized = Math.Max(queryDiscretized, docDiscretized);
            if (Asserts.Enabled && !(maxDiscretized % (8.0 / 4) == 0))
                throw new InvalidOperationException("bad discretized=" + maxDiscretized + " for dim=" + dimensions);
            if (Asserts.Enabled && !(maxDiscretized % (8.0 / 2) == 0))
                throw new InvalidOperationException("bad discretized=" + maxDiscretized + " for dim=" + dimensions);
            return maxDiscretized;
        } 
        else 
        {
            if (Map[enc].queryBits == Map[enc].bits)
            {
                int totalBits = dimensions * Map[enc].bitsPerDim;
                return (totalBits + 7) / 8 * 8 / Map[enc].bitsPerDim;
            }
            int queryDiscretized = (dimensions * Map[enc].queryBitsPerDim + 7) / 8 * 8 / Map[enc].queryBitsPerDim;
            int docDiscretized = (dimensions * Map[enc].bitsPerDim + 7) / 8 * 8 / Map[enc].bitsPerDim;
            int maxDiscretized = Math.Max(queryDiscretized, docDiscretized);
            if (Asserts.Enabled && !(maxDiscretized % (8.0 / Map[enc].queryBitsPerDim) == 0))
                throw new InvalidOperationException("bad discretized=" + maxDiscretized + " for dim=" + dimensions);
            if (Asserts.Enabled && !(maxDiscretized % (8.0 / Map[enc].bitsPerDim) == 0))
                throw new InvalidOperationException("bad discretized=" + maxDiscretized + " for dim=" + dimensions);
            return maxDiscretized;
        }
    }

    public static int GetQueryPackedLength(this ScalarEncoding enc, int dimensions)
    {
        int discretized = enc.GetDiscreteDimensions(dimensions);
        // how many bytes do we need to store the quantized vector?
        int totalBits = discretized * Map[enc].queryBitsPerDim;
        return (totalBits + 7) / 8;
    }

    public static int GetDocPackedLength(this ScalarEncoding enc, int dimensions)
    {
        if (enc == ScalarEncoding.DIBIT_QUERY_NIBBLE)
        {

            int discretized = enc.GetDiscreteDimensions(dimensions);
            // dibit should be stored as two single bits striped
            return 2 * ((discretized + 7) / 8);
        }
        else 
        {
            int discretized = enc.GetDiscreteDimensions(dimensions);
            // how many bytes do we need to store the quantized vector?
            int totalBits = discretized * Map[enc].bitsPerDim;
            return (totalBits + 7) / 8;
        }
    }
    public static ScalarEncoding FromNumBits(int bits)
    {
        foreach (ScalarEncoding encoding in Enum.GetValues<ScalarEncoding>())
        {
            if (Map[encoding].bits == bits)
            {
                return encoding;
            }
        }
        throw new ArgumentException("No encoding for " + bits + " bits");
    }
    public static Optional<ScalarEncoding> FromWireNumber(int wireNumber)
    {
        foreach (ScalarEncoding encoding in Enum.GetValues<ScalarEncoding>())
        {
            if (Map[encoding].wireNumber == wireNumber)
            {
                return Optional<ScalarEncoding>.Of(encoding);
            }
        }
        return Optional<ScalarEncoding>.Empty();
    }
}