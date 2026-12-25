using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestSpanQueryVisitor : LuceneTestCase
{
    private static readonly Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "t1")), Occur.Must).Add(new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "tm2")), Occur.Should).Add(new BoostQuery(new TermQuery(new Term("field1", "tm3")), 2), Occur.Should).Build(), Occur.Must).Add(new BoostQuery(new PhraseQuery.Builder().Add(new Term("field1", "term4")).Add(new Term("field1", "term5")).Build(), 3), Occur.Must).Add(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("field1", "term6")), new SpanTermQuery(new Term("field1", "term7")) }, 2, true), Occur.Must).Add(new TermQuery(new Term("field1", "term8")), Occur.MustNot).Add(new PrefixQuery(new Term("field1", "term9")), Occur.Should).Add(new BoostQuery(new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field2", "term10")), 3), Occur.Must).Build(), 2), Occur.Should).Build();
    public virtual void TestExtractTermsEquivalent()
    {
        HashSet<Term> terms = new HashSet<Term>();
        HashSet<Term> expected = new HashSet<Term>(Arrays.AsList(new Term("field1", "t1"), new Term("field1", "tm2"), new Term("field1", "tm3"), new Term("field1", "term4"), new Term("field1", "term5"), new Term("field1", "term6"), new Term("field1", "term7"), new Term("field2", "term10")));
        query.Visit(QueryVisitor.TermCollector(terms));
        AssertEquals(expected, terms);
    }
}
