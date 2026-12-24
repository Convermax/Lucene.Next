using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public abstract class AbstractEncoder : PayloadEncoder
{
    public virtual BytesRef Encode(char[] buffer)
    {
        return Encode(buffer, 0, buffer.Length);
    }

    public abstract Lucene.Util.BytesRef Encode(char[] buffer, int offset, int length);
}
