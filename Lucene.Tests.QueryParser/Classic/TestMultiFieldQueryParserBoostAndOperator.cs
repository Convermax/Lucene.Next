using Lucene.Analysis.Standard;
using Lucene.Search;
using Lucene.Tests.Util;
using System;
using System.Collections.Generic;

namespace Lucene.Queryparser.Classic;
public class TestMultiFieldQueryParserBoostAndOperator : LuceneTestCase
{
    private MultiFieldQueryParser BoostedParser()
    {
        return new MultiFieldQueryParser(new string[] { "field1", "field2" }, new StandardAnalyzer(), new Dictionary<string, float> { { "field1", 2.0F } });
    }

    private MultiFieldQueryParser PlainParser()
    {
        return new MultiFieldQueryParser(new string[] { "field1", "field2" }, new StandardAnalyzer());
    }

    public virtual void TestSingleTermMultiTermPathWithBoostKeepsShouldClauses()
    {
        MultiFieldQueryParser parser = BoostedParser();
        string queryText = QueryParser.Escape("hello !");
        parser.SetDefaultOperator(QueryParser.Operator.OR);
        AssertEquals("(field1:hello)^2.0 field2:hello", parser.Parse(queryText).ToString());
        parser.SetDefaultOperator(QueryParser.Operator.AND);
        AssertEquals("(field1:hello)^2.0 field2:hello", parser.Parse(queryText).ToString());
    }

    public virtual void TestSingleTermMultiTermPathWithoutBoostIsUnaffected()
    {
        MultiFieldQueryParser parser = PlainParser();
        string queryText = QueryParser.Escape("hello !");
        parser.SetDefaultOperator(QueryParser.Operator.AND);
        AssertEquals("field1:hello field2:hello", parser.Parse(queryText).ToString());
    }

    public virtual void TestMultiTermStillJoinedWithDefaultOperator()
    {
        MultiFieldQueryParser parser = PlainParser();
        parser.SetDefaultOperator(QueryParser.Operator.OR);
        AssertEquals("(field1:firstterm field2:firstterm) (field1:secondterm field2:secondterm)", parser.Parse("firstterm secondterm").ToString());
        parser.SetDefaultOperator(QueryParser.Operator.AND);
        AssertEquals("+(field1:firstterm field2:firstterm) +(field1:secondterm field2:secondterm)", parser.Parse("firstterm secondterm").ToString());
    }

    public virtual void TestMultiTermWithBoostStillJoinedWithDefaultOperator()
    {
        MultiFieldQueryParser parser = BoostedParser();
        parser.SetDefaultOperator(QueryParser.Operator.AND);
        AssertEquals("+((field1:firstterm)^2.0 field2:firstterm) +((field1:secondterm)^2.0 field2:secondterm)", parser.Parse("firstterm secondterm").ToString());
    }

    public virtual void TestSingleTermMultiTermPathWithPrefixQueryKeepsShouldClauses()
    {
        MultiFieldQueryParser parser = PlainParser();
        // Two escaped, whitespace-separated tokens that the analyzer reduces to a single analyzed
        // prefix term, forcing the MultiTerm grammar path.
        string queryText = QueryParser.Escape("hel*") + " " + QueryParser.Escape("!");
        parser.SetDefaultOperator(QueryParser.Operator.AND);
        Query q = parser.Parse(queryText);
        // Whatever the exact PrefixQuery rendering, the two fields must remain an optional
        // disjunction (no leading "+" on either field clause).
        string s = q.ToString();
        AssertFalse("expected no forced MUST on field clauses: " + s, s.StartsWith("+", StringComparison.Ordinal));
    }
}
