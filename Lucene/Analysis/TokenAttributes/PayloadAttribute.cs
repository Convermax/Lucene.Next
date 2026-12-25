using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// <para>
/// The payload of a Token.
/// </para>
/// <para>
/// The payload is stored in the index at each position, and can be used to influence scoring when
/// using Payload-based queries.
/// </para>
/// <para>
/// NOTE: because the payload will be stored at each position, it's usually best to use the
/// minimum number of bytes necessary. Some codec implementations may optimize payload storage when
/// all payloads have the same length.
/// </para>
/// </summary>
/// <remarks>See <c>Lucene.Index.PostingsEnum</c></remarks>
public interface IPayloadAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Returns this Token's payload.
    /// </summary>
    /// <remarks>See <c>SetPayload(BytesRef)</c></remarks>
    BytesRef GetPayload();
    /// <summary>
    /// Sets this Token's payload.
    /// </summary>
    /// <remarks>See <c>GetPayload()</c></remarks>
    void SetPayload(BytesRef payload);
}
