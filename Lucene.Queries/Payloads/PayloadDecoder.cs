using Lucene.Util;

namespace Lucene.Queries.Payloads;

public interface PayloadDecoder
{
    /// <summary>
    /// Compute a float value for the given payload
    /// </summary>
    public delegate float ComputePayloadFactor(BytesRef payload);
    /// <summary>
    /// A {@link PayloadDecoder} that interprets the bytes of a payload as a float
    /// </summary>
    internal static PayloadDecoder.ComputePayloadFactor FLOAT_DECODER = ((bytes) => bytes == null ? 1 : bytes.bytes[bytes.offset]);
}
