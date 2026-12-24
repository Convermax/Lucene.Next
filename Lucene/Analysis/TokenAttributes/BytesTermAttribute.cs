using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

public interface BytesTermAttribute : TermToBytesRefAttribute
{
    /// <summary>
    /// Sets the {@link BytesRef} of the term
    /// </summary>
    void SetBytesRef(BytesRef bytes);
}
