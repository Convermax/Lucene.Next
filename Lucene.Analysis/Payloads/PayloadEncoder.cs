using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// <para>
/// Mainly for use with the DelimitedPayloadTokenFilter, converts char buffers to <see cref="BytesRef"/>.
/// </para>
/// <para>
/// NOTE: This interface is subject to change
/// </para>
/// </summary>
public interface IPayloadEncoder
{
    BytesRef Encode(char[] buffer);
    /// <summary>
    /// Convert a char array to a <see cref="BytesRef"/>
    /// </summary>
    /// <returns>encoded <see cref="BytesRef"/></returns>
    BytesRef Encode(char[] buffer, int offset, int length);
}
