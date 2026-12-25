using Lucene.Util;

namespace Lucene.Queries.Payloads;

/// <summary>
/// Defines a way of converting payloads to float values, for use by <see cref="PayloadScoreQuery"/>
/// </summary>
public interface IPayloadDecoder
{
    /// <summary>
    /// Compute a float value for the given payload
    /// </summary>
    public delegate float ComputePayloadFactor(BytesRef payload);
    /// <summary>
    /// A <see cref="IPayloadDecoder"/> that interprets the bytes of a payload as a float
    /// </summary>
    internal static IPayloadDecoder.ComputePayloadFactor FLOAT_DECODER = (bytes) => bytes == null ? 1 : bytes.bytes[bytes.offset];
}
