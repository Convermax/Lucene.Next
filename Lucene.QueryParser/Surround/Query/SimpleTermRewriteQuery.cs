using Lucene.Index;
using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

internal class SimpleTermRewriteQuery : RewriteQuery<SimpleTerm>
{
    internal SimpleTermRewriteQuery(SimpleTerm srndQuery, string fieldName, BasicQueryFactory qf) : base(srndQuery, fieldName, qf)
    {
    }

    public override Lucene.Search.Query Rewrite(IndexSearcher indexSearcher)
    {
        IList<Lucene.Search.Query> luceneSubQueries = new List<Lucene.Search.Query>();
        srndQuery.VisitMatchingTerms(indexSearcher.GetIndexReader(), fieldName, new AnonymousMatchingTermVisitor(this, luceneSubQueries));
        return (luceneSubQueries.Count == 0) ? MatchNoDocsQuery.INSTANCE : (luceneSubQueries.Count == 1) ? luceneSubQueries[0] : SrndBooleanQuery.MakeBooleanQuery(luceneSubQueries, BooleanClause.Occur.SHOULD); /* OR the subquery terms */
    }

    private sealed class AnonymousMatchingTermVisitor : SimpleTerm.MatchingTermVisitor
    {
        private SimpleTermRewriteQuery pclass;
        private IList<Search.Query> luceneSubQueries;

        public AnonymousMatchingTermVisitor(SimpleTermRewriteQuery pclass, IList<Search.Query> luceneSubQueries)
        {
            this.pclass = pclass;
            this.luceneSubQueries = luceneSubQueries;
        }

        public void VisitMatchingTerm(Term term)
        {
            luceneSubQueries.Add(this.pclass.qf.NewTermQuery(term));
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        // TODO: implement this
        visitor.VisitLeaf(this);
    }
}
