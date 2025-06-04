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
        // UNSIGNED_BYTE(0, (byte) 8, 8)
        UNSIGNED_BYTE,
        /// <summary>
        /// Each dimension is quantized to 4 bits two values are packed into each output byte.
        /// </summary>
         // /**
        //  * Each dimension is quantized to 4 bits two values are packed into each output byte.
        //  */
        // PACKED_NIBBLE(1, (byte) 4, 4)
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
        // SEVEN_BIT(2, (byte) 7, 8)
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
        // SINGLE_BIT_QUERY_NIBBLE(3, (byte) 1, 1, (byte) 4, 4)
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
        // DIBIT_QUERY_NIBBLE(4, (byte) 2, 2, (byte) 4, 4) {
        // 
        //     @Override
        //     public int getDiscreteDimensions(int dimensions) {
        //         int queryDiscretized = (dimensions * 4 + 7) / 8 * 8 / 4;
        //         // we want to force dibit packing to byte boundaries assuming single bit striping
        //         // so we discretize to the same as single bit encoding
        //         int docDiscretized = (dimensions + 7) / 8 * 8;
        //         int maxDiscretized = Math.max(queryDiscretized, docDiscretized);
        //         assert maxDiscretized % (8.0 / 4) == 0 : "bad discretized=" + maxDiscretized + " for dim=" + dimensions;
        //         assert maxDiscretized % (8.0 / 2) == 0 : "bad discretized=" + maxDiscretized + " for dim=" + dimensions;
        //         return maxDiscretized;
        //     }
        // 
        //     @Override
        //     public int getDocPackedLength(int dimensions) {
        //         int discretized = getDiscreteDimensions(dimensions);
        //         // DIBIT should be stored as two single bits striped
        //         return 2 * ((discretized + 7) / 8);
        //     }
        // }
        // 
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
    // private final int wireNumber;
    // private final byte bits, queryBits;
    // private final int bitsPerDim, queryBitsPerDim;
    // ScalarEncoding(int wireNumber, byte bits, int bitsPerDim) {
    //     this.wireNumber = wireNumber;
    //     this.bits = bits;
    //     this.queryBits = bits;
    //     this.bitsPerDim = bitsPerDim;
    //     this.queryBitsPerDim = bitsPerDim;
    // }
    // ScalarEncoding(int wireNumber, byte bits, int bitsPerDim, byte queryBits, int queryBitsPerDim) {
    //     this.wireNumber = wireNumber;
    //     this.bits = bits;
    //     this.queryBits = queryBits;
    //     this.bitsPerDim = bitsPerDim;
    //     this.queryBitsPerDim = queryBitsPerDim;
    // }
    // public boolean isAsymmetric() {
    //     return bits != queryBits;
    // }
    // public int getWireNumber() {
    //     return wireNumber;
    // }
    // /**
    //  * Return the number of bits used per dimension.
    //  */
    // public byte getBits() {
    //     return bits;
    // }
    // public byte getQueryBits() {
    //     return queryBits;
    // }
    // /**
    //  * Return the number of dimensions rounded up to fit into whole bytes.
    //  */
    // public int getDiscreteDimensions(int dimensions) {
    //     if (queryBits == bits) {
    //         int totalBits = dimensions * bitsPerDim;
    //         return (totalBits + 7) / 8 * 8 / bitsPerDim;
    //     }
    //     int queryDiscretized = (dimensions * queryBitsPerDim + 7) / 8 * 8 / queryBitsPerDim;
    //     int docDiscretized = (dimensions * bitsPerDim + 7) / 8 * 8 / bitsPerDim;
    //     int maxDiscretized = Math.max(queryDiscretized, docDiscretized);
    //     assert maxDiscretized % (8.0 / queryBitsPerDim) == 0 : "bad discretized=" + maxDiscretized + " for dim=" + dimensions;
    //     assert maxDiscretized % (8.0 / bitsPerDim) == 0 : "bad discretized=" + maxDiscretized + " for dim=" + dimensions;
    //     return maxDiscretized;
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
    //  * Return the number of bytes required to store a packed vector of the given dimensions.
    //  */
    // public int getDocPackedLength(int dimensions) {
    //     int discretized = getDiscreteDimensions(dimensions);
    //     // how many bytes do we need to store the quantized vector?
    //     int totalBits = discretized * bitsPerDim;
    //     return (totalBits + 7) / 8;
    // }
    // public int getQueryPackedLength(int dimensions) {
    //     int discretized = getDiscreteDimensions(dimensions);
    //     // how many bytes do we need to store the quantized vector?
    //     int totalBits = discretized * queryBitsPerDim;
    //     return (totalBits + 7) / 8;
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