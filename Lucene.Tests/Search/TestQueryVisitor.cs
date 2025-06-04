using Lucene.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestQueryVisitor : LuceneTestCase
{
    private static readonly Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "t1")), BooleanClause.Occur.MUST).Add(new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "tm2")), BooleanClause.Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field1", "tm3")), 2), BooleanClause.Occur.SHOULD).Build(), BooleanClause.Occur.MUST).Add(new BoostQuery(new PhraseQuery.Builder().Add(new Term("field1", "term4")).Add(new Term("field1", "term5")).Build(), 3), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("field1", "term8")), BooleanClause.Occur.MUST_NOT).Add(new PrefixQuery(new Term("field1", "term9")), BooleanClause.Occur.SHOULD).Add(new BoostQuery(new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field2", "term10")), 3), BooleanClause.Occur.MUST).Build(), 2), BooleanClause.Occur.SHOULD).Build();
    public virtual void TestExtractTermsEquivalent()
    {
        HashSet<Term> terms = new HashSet<Term>();
        HashSet<Term> expected = new HashSet<Term>(DummyArrays.AsList(new Term("field1", "t1"), new Term("field1", "tm2"), new Term("field1", "tm3"), new Term("field1", "term4"), new Term("field1", "term5"), new Term("field2", "term10")));
        query.Visit(QueryVisitor.TermCollector(terms));
        AssertEquals(expected, terms);
    }

    public virtual void ExtractAllTerms()
    {
        HashSet<Term> terms = new HashSet<Term>();
        QueryVisitor visitor = new AnonymousQueryVisitor(terms);
        HashSet<Term> expected = new HashSet<Term>(DummyArrays.AsList(new Term("field1", "t1"), new Term("field1", "tm2"), new Term("field1", "tm3"), new Term("field1", "term4"), new Term("field1", "term5"), new Term("field1", "term8"), new Term("field2", "term10")));
        query.Visit(visitor);
        AssertEquals(expected, terms);
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] ts)
        {
            terms.AddAll(DummyArrays.AsList(ts));
        }

        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            return this;
        }

        private readonly HashSet<Term> terms;
        public AnonymousQueryVisitor(HashSet<Term> terms)
        {
            this.terms = terms;
        }
    }

    public virtual void ExtractTermsFromField()
    {
        HashSet<Term> actual = new HashSet<Term>();
        HashSet<Term> expected = new HashSet<Term>(DummyArrays.AsList(new Term("field2", "term10")));
        query.Visit(new AnonymousQueryVisitor1(actual));
        AssertEquals(expected, actual);
    }

    private sealed class AnonymousQueryVisitor1 : QueryVisitor
    {
        private HashSet<Term> actual;

        public AnonymousQueryVisitor1(HashSet<Term> actual)
        {
            this.actual = actual;
        }

        public override bool AcceptField(string field)
        {
            return "field2".Equals(field);
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            actual.AddAll(DummyArrays.AsList(terms));
        }
    }

    internal class BoostedTermExtractor : QueryVisitor
    {
        internal readonly float boost;
        internal readonly Dictionary<Term, float> termsToBoosts;
        internal BoostedTermExtractor(float boost, Dictionary<Term, float> termsToBoosts)
        {
            this.boost = boost;
            this.termsToBoosts = termsToBoosts;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            foreach (Term term in terms)
            {
                termsToBoosts.Put(term, boost);
            }
        }

        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            if (parent is BoostQuery)
            {
                return new BoostedTermExtractor(boost * ((BoostQuery)(parent)).GetBoost(), termsToBoosts);
            }

            return base.GetSubVisitor(occur, parent);
        }
    }

    public virtual void TestExtractTermsAndBoosts()
    {
        Dictionary<Term, float> termsToBoosts = new Dictionary<Term, float>();
        query.Visit(new BoostedTermExtractor(1, termsToBoosts));
        Dictionary<Term, float> expected = new Dictionary<Term, float>();
        expected.Put(new Term("field1", "t1"), 1F);
        expected.Put(new Term("field1", "tm2"), 1F);
        expected.Put(new Term("field1", "tm3"), 2F);
        expected.Put(new Term("field1", "term4"), 3F);
        expected.Put(new Term("field1", "term5"), 3F);
        expected.Put(new Term("field2", "term10"), 6F);
        AssertEquals(expected, termsToBoosts);
    }

    public virtual void TestLeafQueryTypeCounts()
    {
        Dictionary<Type, int> queryCounts = new Dictionary<Type, int>();
        query.Visit(new AnonymousQueryVisitor2(queryCounts));
        AssertEquals(4, queryCounts[typeof(TermQuery)]);
        AssertEquals(1, queryCounts[typeof(PhraseQuery)]);
    }

    private sealed class AnonymousQueryVisitor2 : QueryVisitor
    {
        private Dictionary<Type, int> queryCounts;

        public AnonymousQueryVisitor2(Dictionary<Type, int> queryCounts)
        {
            this.queryCounts = queryCounts;
        }

        private void CountQuery(Query q)
        {
            queryCounts.Compute(q.GetType(), ((_, i) =>
            {
                if (i == null)
                {
                    return 1;
                }

                return i + 1;
            }));
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            CountQuery(query);
        }

        public override void VisitLeaf(Query query)
        {
            CountQuery(query);
        }
    }

    internal abstract class QueryNode : QueryVisitor
    {
        internal readonly IList<QueryNode> children = new List<QueryNode>();
        internal abstract int GetWeight();
        internal abstract void CollectTerms(HashSet<Term> terms);
        internal abstract bool NextTermSet();
        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            if (occur == BooleanClause.Occur.MUST || occur == BooleanClause.Occur.FILTER)
            {
                QueryNode subn = new ConjunctionNode();
                children.Add(subn);
                return subn;
            }

            if (occur == BooleanClause.Occur.MUST_NOT)
            {
                return QueryVisitor.EMPTY_VISITOR;
            }

            if (parent is BooleanQuery bq)
            {
                if (bq.GetClauses(BooleanClause.Occur.MUST).Count > 0 || bq.GetClauses(BooleanClause.Occur.FILTER).Count > 0)
                {
                    return QueryVisitor.EMPTY_VISITOR;
                }
            }

            DisjunctionNode n = new DisjunctionNode();
            children.Add(n);
            return n;
        }
    }

    internal class TermNode : QueryNode
    {
        internal readonly Term term;
        internal TermNode(Term term)
        {
            this.term = term;
        }

        internal override int GetWeight()
        {
            return term.Text().Length;
        }

        internal override void CollectTerms(HashSet<Term> terms)
        {
            terms.Add(term);
        }

        internal override bool NextTermSet()
        {
            return false;
        }

        public override string ToString()
        {
            return "TERM(" + term.ToString() + ")";
        }
    }

    internal class ConjunctionNode : QueryNode
    {
        internal override int GetWeight()
        {
            children.Sort(Comparator.ComparingInt<QueryNode>(v => v.GetWeight()));
            return children[0].GetWeight();
        }

        internal override void CollectTerms(HashSet<Term> terms)
        {
            children.Sort(Comparator.ComparingInt<QueryNode>(v => v.GetWeight()));
            children[0].CollectTerms(terms);
        }

        internal override bool NextTermSet()
        {
            children.Sort(Comparator.ComparingInt<QueryNode>(v => v.GetWeight()));
            if (children[0].NextTermSet())
            {
                return true;
            }

            if (children.Count == 1)
            {
                return false;
            }

            children.Remove(0);
            return true;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            foreach (Term term in terms)
            {
                children.Add(new TermNode(term));
            }
        }

        public override string ToString()
        {
            return children.Stream().Map(v => v.ToString()).Collect(Collectors.Joining(",", "AND(", ")"));
        }

        private readonly TestQueryVisitor pclass;
    }

    internal class DisjunctionNode : QueryNode
    {
        internal override int GetWeight()
        {
            children.Sort(Comparator.ComparingInt<QueryNode>(v => v.GetWeight()).Reversed());
            return children[0].GetWeight();
        }

        internal override void CollectTerms(HashSet<Term> terms)
        {
            foreach (QueryNode child in children)
            {
                child.CollectTerms(terms);
            }
        }

        internal override bool NextTermSet()
        {
            bool next = false;
            foreach (QueryNode child in children)
            {
                next |= child.NextTermSet();
            }

            return next;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            foreach (Term term in terms)
            {
                children.Add(new TermNode(term));
            }
        }

        public override string ToString()
        {
            return children.Stream().Map(v => v.ToString()).Collect(Collectors.Joining(",", "OR(", ")"));
        }

        private readonly TestQueryVisitor pclass;
    }

    public virtual void TestExtractMatchingTermSet()
    {
        QueryNode extractor = new ConjunctionNode();
        query.Visit(extractor);
        HashSet<Term> minimumTermSet = new HashSet<Term>();
        extractor.CollectTerms(minimumTermSet);
        HashSet<Term> expected1 = new HashSet<Term>(Collections.SingletonList(new Term("field1", "t1")));
        AssertEquals(expected1, minimumTermSet);
        AssertTrue(extractor.NextTermSet());
        HashSet<Term> expected2 = new HashSet<Term>(DummyArrays.AsList(new Term("field1", "tm2"), new Term("field1", "tm3")));
        minimumTermSet.Clear();
        extractor.CollectTerms(minimumTermSet);
        AssertEquals(expected2, minimumTermSet);
        BooleanQuery bq = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(new TermQuery(new Term("f", "1")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("f", "61")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("f", "211")), BooleanClause.Occur.FILTER).Add(new TermQuery(new Term("f", "5")), BooleanClause.Occur.SHOULD).Build(), BooleanClause.Occur.SHOULD).Add(new PhraseQuery("f", "3333", "44444"), BooleanClause.Occur.SHOULD).Build();
        QueryNode ex2 = new ConjunctionNode();
        bq.Visit(ex2);
        HashSet<Term> expected3 = new HashSet<Term>(DummyArrays.AsList(new Term("f", "1"), new Term("f", "3333")));
        minimumTermSet.Clear();
        ex2.CollectTerms(minimumTermSet);
        AssertEquals(expected3, minimumTermSet);
        // force sort order
        ex2.GetWeight();
        AssertEquals("AND(AND(OR(AND(TERM(f:3333),TERM(f:44444)),AND(TERM(f:1),TERM(f:61),AND(TERM(f:211))))))", ex2.ToString());
    }
}