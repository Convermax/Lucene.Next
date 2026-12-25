using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Base class for payload encoders.
/// </summary>
public abstract class AbstractEncoder : IPayloadEncoder
{
    public virtual BytesRef Encode(char[] buffer)
    {
        return Encode(buffer, 0, buffer.Length);
    }

    public abstract BytesRef Encode(char[] buffer, int offset, int length);
}
