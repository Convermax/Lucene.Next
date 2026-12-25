using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Query that matches String prefixes
/// </summary>
public class SrndPrefixQuery : SimpleTerm
{
    private readonly CompiledAutomaton compiled;
    public SrndPrefixQuery(string prefix, bool quoted, char truncator) : base(quoted)
    {
        this.prefix = prefix;
        compiled = new CompiledAutomaton(PrefixQuery.ToAutomaton(new BytesRef(prefix)), true, true, true);
        this.truncator = truncator;
    }

    private readonly string prefix;
    public virtual string GetPrefix()
    {
        return prefix;
    }

    private readonly char truncator;
    public virtual char GetSuffixOperator()
    {
        return truncator;
    }

    public override string ToStringUnquoted()
    {
        return GetPrefix();
    }

    protected override void SuffixToString(StringBuilder r)
    {
        r.Append(GetSuffixOperator());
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
