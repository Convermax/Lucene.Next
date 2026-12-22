using Lucene.Index;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Surround.Query;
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