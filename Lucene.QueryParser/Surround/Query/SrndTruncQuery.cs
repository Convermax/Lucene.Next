using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Query that matches wildcards
/// </summary>
public class SrndTruncQuery : SimpleTerm
{
    public SrndTruncQuery(string truncated) : base(false)
    {
        /* not quoted */
        this.truncated = truncated;
        compiled = new CompiledAutomaton(WildcardQuery.ToAutomaton(new Term(null, truncated)), false, true, true);
    }

    private readonly string truncated;
    private readonly CompiledAutomaton compiled;
    public virtual string GetTruncated()
    {
        return truncated;
    }

    public override string ToStringUnquoted()
    {
        return GetTruncated();
    }

    public override void VisitMatchingTerms(IndexReader reader, string fieldName, IMatchingTermVisitor mtv)
    {
        Terms terms = MultiTerms.GetTerms(reader, fieldName);
        if (terms != null)
        {
            TermsEnum termsEnum = compiled.GetTermsEnum(terms);
            BytesRef br;
            while ((br = termsEnum.Next()) != null)
            {
                mtv.VisitMatchingTerm(new Term(fieldName, BytesRef.DeepCopyOf(br)));
            }
        }
    }
}
