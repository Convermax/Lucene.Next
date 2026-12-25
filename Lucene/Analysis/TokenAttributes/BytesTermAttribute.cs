using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// This attribute can be used if you have the raw term bytes to be indexed. It can be used as
/// replacement for <see cref="ICharTermAttribute"/>, if binary terms should be indexed.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IBytesTermAttribute : ITermToBytesRefAttribute
{
    /// <summary>
    /// Sets the <see cref="BytesRef"/> of the term
    /// </summary>
    void SetBytesRef(BytesRef bytes);
}
