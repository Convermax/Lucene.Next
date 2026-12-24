using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Subclass of FilteredTermsEnum for enumerating a single term.
/// </para>
/// <para>
/// For example, this can be used by <see cref="Lucene.Search.MultiTermQuery"/>s that need only visit one term, but
/// want to preserve MultiTermQuery semantics such as <see cref="Lucene.Search.MultiTermQuery.GetRewriteMethod"/>.
/// </para>
/// </summary>
public sealed class SingleTermsEnum : FilteredTermsEnum
{
    private readonly BytesRef singleRef;
    /// <summary>
    /// <para>
    /// Creates a new <c>SingleTermsEnum</c>.
    /// </para>
    /// <para>
    /// After calling the constructor the enumeration is already pointing to the term, if it exists.
    /// </para>
    /// </summary>
    public SingleTermsEnum(TermsEnum tenum, BytesRef termText) : base(tenum)
    {
        singleRef = termText;
        SetInitialSeekTerm(termText);
    }

    protected override AcceptStatus Accept(BytesRef term)
    {
        return term.Equals(singleRef) ? AcceptStatus.YES : AcceptStatus.END;
    }
}
