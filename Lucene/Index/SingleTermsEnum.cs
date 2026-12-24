using Lucene.Util;

namespace Lucene.Index;

public sealed class SingleTermsEnum : FilteredTermsEnum
{
    private readonly BytesRef singleRef;
    /// <summary>
    /// Creates a new <code>SingleTermsEnum</code>.
    ///
    /// <p>After calling the constructor the enumeration is already pointing to the term, if it exists.
    /// </summary>
    public SingleTermsEnum(Lucene.Index.TermsEnum tenum, BytesRef termText) : base(tenum)
    {
        singleRef = termText;
        SetInitialSeekTerm(termText);
    }

    protected override AcceptStatus Accept(BytesRef term)
    {
        return term.Equals(singleRef) ? AcceptStatus.YES : AcceptStatus.END;
    }
}
