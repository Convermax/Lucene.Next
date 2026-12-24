using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

public interface TermToBytesRefAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Retrieve this attribute's BytesRef. The bytes are updated from the current term. The
    /// implementation may return a new instance or keep the previous one.
    /// </summary>
    /// <returns>a BytesRef to be indexed (only stays valid until token stream gets incremented)</returns>
    BytesRef GetBytesRef();
}
