using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A filtered TermsEnum that uses a BytesRefHash as a filter
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SeekingTermSetTermsEnum : FilteredTermsEnum
{
    private readonly BytesRefHash terms;
    private readonly int[] ords;
    private readonly int lastElement;

    private readonly BytesRef lastTerm;
    private readonly BytesRef spare = new BytesRef();

    private BytesRef seekTerm;
    private int upto = 0;

    /// <summary>
    /// Constructor
    /// </summary>
    public SeekingTermSetTermsEnum(TermsEnum tenum, BytesRefHash terms, int[] ords) : base(tenum)
    {
        this.terms = terms;
        this.ords = ords;
        lastElement = terms.Count - 1;
        lastTerm = terms.Get(ords[lastElement], new BytesRef());
        seekTerm = terms.Get(ords[upto], spare);
    }

    protected override BytesRef NextSeekTerm(BytesRef currentTerm)
    {
        BytesRef temp = seekTerm;
        seekTerm = null;
        return temp;
    }

    protected override AcceptStatus Accept(BytesRef term)
    {
        if (term.CompareTo(lastTerm) > 0)
        {
            return AcceptStatus.End;
        }

        BytesRef currentTerm = terms.Get(ords[upto], spare);
        if (term.CompareTo(currentTerm) == 0)
        {
            if (upto == lastElement)
            {
                return AcceptStatus.Yes;
            }
            else
            {
                seekTerm = terms.Get(ords[++upto], spare);
                return AcceptStatus.YesAndSeek;
            }
        }
        else
        {
            if (upto == lastElement)
            {
                return AcceptStatus.No;
            }
            else
            { // Our current term doesn't match the given term.
                int cmp;
                do
                { // We maybe are behind the given term by more than one step. Keep incrementing till
                    // we're the same or higher.
                    if (upto == lastElement)
                    {
                        return AcceptStatus.No;
                    }
                    // typically the terms dict is a superset of query's terms so it's unusual that we have to
                    // skip many of
                    // our terms so we don't do a binary search here
                    seekTerm = terms.Get(ords[++upto], spare);
                }
                while ((cmp = seekTerm.CompareTo(term)) < 0);
                if (cmp == 0)
                {
                    if (upto == lastElement)
                    {
                        return AcceptStatus.Yes;
                    }

                    seekTerm = terms.Get(ords[++upto], spare);
                    return AcceptStatus.YesAndSeek;
                }
                else
                {
                    return AcceptStatus.NoAndSeek;
                }
            }
        }
    }
}
