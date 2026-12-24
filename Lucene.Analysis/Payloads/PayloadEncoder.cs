using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public interface PayloadEncoder
{
    BytesRef Encode(char[] buffer);
    /// <summary>
    /// Convert a char array to a {@link BytesRef}
    /// </summary>
    /// <returns>encoded {@link BytesRef}</returns>
    BytesRef Encode(char[] buffer, int offset, int length);
}
