using Lucene.Index;
using Lucene.Util.Hnsw;

namespace Lucene.Util.Quantization;

/// <summary>
/// Quantized vector reader
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IQuantizedVectorsReader : IDisposable, IAccountable
{
    BaseQuantizedByteVectorValues GetQuantizedVectorValues(string fieldName);
    ScalarQuantizer GetQuantizationState(string fieldName);
    /// <summary>
    /// Provides a scorer for merging this quantized vector reader. This way any additional merging
    /// logic can be implemented by the user of this class.
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to merge</param>
    /// <param name = "segmentWriteState">the SegmentWriteState to write temporary files if needed</param>
    /// <returns>a scorer over the newly merged flat vectors, which should be closed as it may hold
    ///     temporary file handles to read over auxiliary data structures</returns>
    /// <exception cref = "IOException">if an I/O error occurs when merging</exception>
    ICloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState);
}
