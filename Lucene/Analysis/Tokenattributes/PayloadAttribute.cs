using Lucene.Util;

namespace Lucene.Analysis.Tokenattributes;

public interface PayloadAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Returns this Token's payload.
    /// </summary>
    /// <remarks>@see#setPayload(BytesRef)</remarks>
    BytesRef GetPayload();
    /// <summary>
    /// Sets this Token's payload.
    /// </summary>
    /// <remarks>@see#getPayload()</remarks>
    void SetPayload(BytesRef payload);
}
