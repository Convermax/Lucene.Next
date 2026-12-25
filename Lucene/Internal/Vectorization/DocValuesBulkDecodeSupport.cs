namespace Lucene.Internal.Vectorization;

/// <summary>
/// <para>
/// Interface for SIMD-accelerated doc values bulk decode operations.
/// </para>
/// <para>
/// Implementations decode byte-aligned packed numeric values into a <c>long[]</c> destination.
/// The default scalar implementation is used when the Panama Vector API is unavailable; a
/// SIMD-accelerated implementation is used otherwise.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IDocValuesBulkDecodeSupport
{
    /// <summary>
    /// Decodes <c>count</c> byte-aligned packed values from <c>bytes</c> into <c>values</c>.
    /// </summary>
    /// <param name="bytes">source bytes encoded like <c>LongValues</c> produced by packed <c>DirectReader</c></param>
    /// <param name="bytesOffset">first byte to read</param>
    /// <param name="bitsPerValue">number of bits per value, must be a multiple of 8</param>
    /// <param name="values">destination values</param>
    /// <param name="valuesOffset">first destination slot</param>
    /// <param name="count">number of values to decode</param>
    void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count);
}
