namespace Lucene.Internal.Vectorization;

public interface DocValuesBulkDecodeSupport
{
    /// <summary>
    /// Decodes {@code count} byte-aligned packed values from {@code bytes} into {@code values}.
    /// </summary>
    /// <param name = "bytes">source bytes encoded like {@link LongValues} produced by packed {@code
    ///     DirectReader}</param>
    /// <param name = "bytesOffset">first byte to read</param>
    /// <param name = "bitsPerValue">number of bits per value, must be a multiple of 8</param>
    /// <param name = "values">destination values</param>
    /// <param name = "valuesOffset">first destination slot</param>
    /// <param name = "count">number of values to decode</param>
    void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count);
}
