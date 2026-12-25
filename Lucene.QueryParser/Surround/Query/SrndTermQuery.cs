using Lucene.Index;
using Lucene.Util;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Simple single-term clause
/// </summary>
public class SrndTermQuery : SimpleTerm
{
    public SrndTermQuery(string termText, bool quoted) : base(quoted)
    {
        this.termText = termText;
    }

    private readonly string termText;
    public virtual string TermText => termText;

    public virtual Term GetLuceneTerm(string fieldName)
    {
        return new Term(fieldName, TermText);
    }

    public override string ToStringUnquoted()
    {
        return TermText;
    }

    public override void VisitMatchingTerms(IndexReader reader, string fieldName, IMatchingTermVisitor mtv)
    {
        /* check term presence in index here for symmetry with other SimpleTerm's */
        Terms terms = MultiTerms.GetTerms(reader, fieldName);
        if (terms != null)
        {
            TermsEnum termsEnum = terms.GetIterator();
            TermsEnum.SeekStatus status = termsEnum.SeekCeil(new BytesRef(TermText));
            if (status == TermsEnum.SeekStatus.Found)
            {
                mtv.VisitMatchingTerm(GetLuceneTerm(fieldName));
            }
        }
    }
}
