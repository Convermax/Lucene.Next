using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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
public class TestMultiTermQueryRewrites : LuceneTestCase
{
    internal static Lucene.Store.Directory dir, sdir1, sdir2;
    internal static IndexReader reader, multiReader, multiReaderDupls;
    internal static IndexSearcher searcher, multiSearcher, multiSearcherDupls;
    public TestMultiTermQueryRewrites()
    {
        dir = NewDirectory();
        sdir1 = NewDirectory();
        sdir2 = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, new MockAnalyzer(Random()));
        RandomIndexWriter swriter1 = new RandomIndexWriter(Random(), sdir1, new MockAnalyzer(Random()));
        RandomIndexWriter swriter2 = new RandomIndexWriter(Random(), sdir2, new MockAnalyzer(Random()));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("data", Convert.ToString(i), Field.Store.NO));
            writer.AddDocument(doc);
            ((i % 2 == 0) ? swriter1 : swriter2).AddDocument(doc);
        }

        writer.ForceMerge(1);
        swriter1.ForceMerge(1);
        swriter2.ForceMerge(1);
        writer.Dispose();
        swriter1.Dispose();
        swriter2.Dispose();
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        multiReader = new MultiReader(new IndexReader[] { DirectoryReader.Open(sdir1), DirectoryReader.Open(sdir2) }, true);
        multiSearcher = NewSearcher(multiReader);
        multiReaderDupls = new MultiReader(new IndexReader[] { DirectoryReader.Open(sdir1), DirectoryReader.Open(dir) }, true);
        multiSearcherDupls = NewSearcher(multiReaderDupls);
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        multiReader.Dispose();
        multiReaderDupls.Dispose();
        dir.Dispose();
        sdir1.Dispose();
        sdir2.Dispose();
        reader = multiReader = multiReaderDupls = null;
        searcher = multiSearcher = multiSearcherDupls = null;
        dir = sdir1 = sdir2 = null;
    }

    private Query ExtractInnerQuery(Query q)
    {
        if (q is ConstantScoreQuery)
        {
            // wrapped as ConstantScoreQuery
            q = ((ConstantScoreQuery)(q)).GetQuery();
        }

        return q;
    }

    private Term ExtractTerm(Query q)
    {
        q = ExtractInnerQuery(q);
        return ((TermQuery)(q)).GetTerm();
    }

    private void CheckBooleanQueryOrder(Query q)
    {
        q = ExtractInnerQuery(q);
        BooleanQuery bq = (BooleanQuery)(q);
        Term last = null, act;
        foreach (BooleanClause clause in bq.Clauses())
        {
            act = ExtractTerm(clause.query);
            if (last != null)
            {
                AssertTrue("sort order of terms in BQ violated", last.CompareTo(act) < 0);
            }

            last = act;
        }
    }

    private void CheckDuplicateTerms(MultiTermQuery.RewriteMethod method)
    {
        MultiTermQuery mtq = TermRangeQuery.NewStringRange("data", "2", "7", true, true, method);
        Query q1 = searcher.Rewrite(mtq);
        Query q2 = multiSearcher.Rewrite(mtq);
        Query q3 = multiSearcherDupls.Rewrite(mtq);
        if (VERBOSE)
        {
            DummySystem.@out.Println();
            DummySystem.@out.Println("single segment: " + q1);
            DummySystem.@out.Println("multi segment: " + q2);
            DummySystem.@out.Println("multi segment with duplicates: " + q3);
        }

        AssertEquals("The multi-segment case must produce same rewritten query", q1, q2);
        AssertNotEquals("The multi-segment case with duplicates must produce rewritten query with different term freqs", q1, q3);
        CheckBooleanQueryOrder(q1);
        CheckBooleanQueryOrder(q2);
        CheckBooleanQueryOrder(q3);
    }

    public virtual void TestRewritesWithDuplicateTerms()
    {
        CheckDuplicateTerms(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        CheckDuplicateTerms(MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE);
        // use a large PQ here to only test duplicate terms and dont mix up when all scores are equal
        CheckDuplicateTerms(new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(1024));
        CheckDuplicateTerms(new MultiTermQuery.TopTermsBoostOnlyBooleanQueryRewrite(1024));
    }

    private void CheckBooleanQueryBoosts(BooleanQuery bq)
    {
        foreach (BooleanClause clause in bq.Clauses())
        {
            BoostQuery boostQ = (BoostQuery)(clause.query);
            TermQuery mtq = (TermQuery)(boostQ.GetQuery());
            AssertEquals("Parallel sorting of boosts in rewrite mode broken", float.Parse(mtq.GetTerm().Text()), boostQ.GetBoost(), 0);
        }
    }

    private void CheckBoosts(MultiTermQuery.RewriteMethod method)
    {
        MultiTermQuery mtq = new AnonymousMultiTermQuery("data", method);
        Query q1 = searcher.Rewrite(mtq);
        Query q2 = multiSearcher.Rewrite(mtq);
        Query q3 = multiSearcherDupls.Rewrite(mtq);
        if (VERBOSE)
        {
            DummySystem.@out.Println();
            DummySystem.@out.Println("single segment: " + q1);
            DummySystem.@out.Println("multi segment: " + q2);
            DummySystem.@out.Println("multi segment with duplicates: " + q3);
        }

        AssertEquals("The multi-segment case must produce same rewritten query", q1, q2);
        AssertEquals("The multi-segment case with duplicates must produce same rewritten query", q1, q3);
        if (q1 is MatchNoDocsQuery)
        {
            AssertTrue(q1 is MatchNoDocsQuery);
            AssertTrue(q3 is MatchNoDocsQuery);
        }
        else
        {
            CheckBooleanQueryBoosts((BooleanQuery)(q1));
            CheckBooleanQueryBoosts((BooleanQuery)(q2));
            CheckBooleanQueryBoosts((BooleanQuery)(q3));
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
        }
    }

    private sealed class AnonymousFilteredTermsEnum : FilteredTermsEnum
    {
        internal readonly BoostAttribute boostAtt;

        public AnonymousFilteredTermsEnum(TermsEnum tenum) : base(tenum)
        {
            boostAtt = Attributes().AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        }

        protected override AcceptStatus Accept(BytesRef term)
        {
            boostAtt.SetBoost(float.Parse(term.Utf8ToString()));
            if (term.length == 0)
            {
                return AcceptStatus.NO;
            }

            char c = (char)((term.bytes[term.offset] & 0xff));
            if (c >= '2')
            {
                if (c <= '7')
                {
                    return AcceptStatus.YES;
                }
                else
                {
                    return AcceptStatus.END;
                }
            }
            else
            {
                return AcceptStatus.NO;
            }
        }
    }

    private sealed class AnonymousMultiTermQuery : MultiTermQuery
    {
        public AnonymousMultiTermQuery(string field, RewriteMethod rewriteMethod) : base(field, rewriteMethod)
        {
        }

        protected override Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
        {
            return new AnonymousFilteredTermsEnum(terms.GetEnumerator());
        }

        public override string ToString(string field)
        {
            return "dummy";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }
    }

    public virtual void TestBoosts()
    {
        CheckBoosts(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        // use a large PQ here to only test boosts and dont mix up when all scores are equal
        CheckBoosts(new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(1024));
    }

    private void CheckMaxClauseLimitation(MultiTermQuery.RewriteMethod method)
    {
        int savedMaxClauseCount = IndexSearcher.GetMaxClauseCount();
        IndexSearcher.SetMaxClauseCount(3);
        MultiTermQuery mtq = TermRangeQuery.NewStringRange("data", "2", "7", true, true, method);
        try
        {
            IndexSearcher.TooManyClauses expected = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
            {
                multiSearcherDupls.Rewrite(mtq);
            }));
            //  Maybe remove this assert in later versions, when internal API changes:
            AssertTrue("Should throw BooleanQuery.TooManyClauses with a stacktrace containing checkMaxClauseCount()", expected.StackTrace.Contains("CheckMaxClauseCount"));
        }
        finally
        {
            IndexSearcher.SetMaxClauseCount(savedMaxClauseCount);
        }
    }

    private void CheckNoMaxClauseLimitation(MultiTermQuery.RewriteMethod method)
    {
        int savedMaxClauseCount = IndexSearcher.GetMaxClauseCount();
        IndexSearcher.SetMaxClauseCount(3);
        MultiTermQuery mtq = TermRangeQuery.NewStringRange("data", "2", "7", true, true, method);
        try
        {
            multiSearcherDupls.Rewrite(mtq);
        }
        finally
        {
            IndexSearcher.SetMaxClauseCount(savedMaxClauseCount);
        }
    }

    public virtual void TestMaxClauseLimitations()
    {
        CheckMaxClauseLimitation(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        CheckMaxClauseLimitation(MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE);
        CheckNoMaxClauseLimitation(MultiTermQuery.CONSTANT_SCORE_REWRITE);
        CheckNoMaxClauseLimitation(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE);
        CheckNoMaxClauseLimitation(new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(1024));
        CheckNoMaxClauseLimitation(new MultiTermQuery.TopTermsBoostOnlyBooleanQueryRewrite(1024));
    }

    public virtual void TestDocFreqAfterTermAndFuzzyRewrite()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        foreach (string s in new string[]
        {
            "aaaa",
            "aaab",
            "aaab"
        }

        )
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("text", s, Field.Store.NO));
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BooleanQuery bq = new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("text", "aaaa")), 2.0F), BooleanClause.Occur.SHOULD).Add(new FuzzyQuery(new Term("text", "aaaa"), 1), BooleanClause.Occur.SHOULD).Build();
        BooleanQuery rewritten = (BooleanQuery)(searcher.Rewrite(bq));
        IList<TermQuery> termQueries = ExtractTermQueries(rewritten, new List<TermQuery>());
        // check if "aaaa" term query was kept and not merged with blended term query
        // with wrong docFreq produced from fuzzy query
        bool found = termQueries.Stream().AnyMatch(((q) => q.GetTerm().Text().Equals("aaaa") && q.GetTermStates() == null));
        AssertTrue(found);
        IOUtils.Dispose(reader, w, dir);
    }

    private IList<TermQuery> ExtractTermQueries(Query query, IList<TermQuery> result)
    {
        if (query is BooleanQuery)
        {
            ((BooleanQuery)(query)).Clauses().ForEach(((c) => ExtractTermQueries(c.query, result)));
        }
        else if (query is BoostQuery)
        {
            ExtractTermQueries(((BoostQuery)(query)).GetQuery(), result);
        }
        else if (query is TermQuery)
        {
            result.Add((TermQuery)(query));
        }

        return result;
    }
}