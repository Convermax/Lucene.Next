using Lucene.Analysis;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Search.Highlight.Custom;

/// <summary>
/// Tests the extensibility of <see cref="WeightedSpanTermExtractor"/> and <see cref="QueryScorer"/> in a user
/// defined package
/// </summary>
public class TestHighlightCustomQuery : LuceneTestCase
{
    private static readonly string FieldName = "contents";

    public virtual void TestCustomQueryHighlight()
    {
        string s1 = "I call our world Flatland, not because we call it so,";

        // Verify that a query against the default field results in text being
        // highlighted
        // regardless of the field name.
        CustomQuery q = new CustomQuery(new Term(FieldName, "world"));

        string expected = "I call our <B>world</B> Flatland, not because we call it so,";
        string observed = HighlightField(q, "SOME_FIELD_NAME", s1);
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Query in the default field results in text for *ANY* field being highlighted", expected, observed);

        // Verify that a query against a named field does not result in any
        // highlighting
        // when the query field name differs from the name of the field being
        // highlighted,
        // which in this example happens to be the default field name.
        q = new CustomQuery(new Term("text", "world"));

        expected = s1;
        observed = HighlightField(q, FieldName, s1);
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Query in a named field does not result in highlighting when that field isn't in the query", s1, HighlightField(q, FieldName, s1));
    }

    public virtual void TestHighlightKnownQuery()
    {
        WeightedSpanTermExtractor extractor = new AnonymousWeightedSpanTermExtractor();
        IDictionary<string, WeightedSpanTerm> terms = extractor.GetWeightedSpanTerms(new TermQuery(new Term("bar", "quux")), 3, new CannedTokenStream());
        // no foo
        AssertEquals(Collections.Singleton("quux"), terms.KeySet());
    }

    private sealed class AnonymousWeightedSpanTermExtractor() : WeightedSpanTermExtractor
    {
        protected override void ExtractUnknownQuery(Query query, IDictionary<string, WeightedSpanTerm> terms)
        {
            terms.Put("foo", new WeightedSpanTerm(3, "foo"));
        }
    }

    public virtual void TestHighlightQueryRequiringMetadata()
    {
        string text = "The blue galaxy contains many bright stars";

        // Anonymous subclass of the existing CustomQuery to inject the metadata call
        CustomQuery q = new AnonymousCustomQuery();

        string expected = "The blue <B>galaxy</B> contains many bright stars";
        string observed = HighlightField(q, FieldName, text);

        AssertEquals("Highlighter should support queries that perform schema/metadata lookups during rewrite", expected, observed);
    }

    private sealed class AnonymousCustomQuery() : CustomQuery(new Term(FieldName, "galaxy"))
    {
        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            if (indexSearcher.IndexReader is Lucene.Index.LeafReader)
            {
                _ = ((Lucene.Index.LeafReader)indexSearcher.IndexReader).FieldInfos;
            }

            return base.Rewrite(indexSearcher);
        }
    }

    /// <summary>
    /// This method intended for use with <c>testHighlightingWithDefaultField()</c>
    /// </summary>
    private string HighlightField(Query query, string fieldName, string text)
    {
        using (MockAnalyzer mockAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset))
        using (TokenStream tokenStream = mockAnalyzer.GetTokenStream(fieldName, text))
        {
            // Assuming "<B>", "</B>" used to highlight
            SimpleHTMLFormatter formatter = new SimpleHTMLFormatter();
            MyQueryScorer scorer = new MyQueryScorer(query, fieldName, FieldName);
            Highlighter highlighter = new Highlighter(formatter, scorer);
            highlighter.TextFragmenter = new SimpleFragmenter(int.MaxValue);

            string rv = highlighter.GetBestFragments(tokenStream, text, 1, "(FIELD TEXT TRUNCATED)");
            return rv.Length == 0 ? text : rv;
        }
    }

    public class MyWeightedSpanTermExtractor : WeightedSpanTermExtractor
    {
        public MyWeightedSpanTermExtractor()
        {
        }

        public MyWeightedSpanTermExtractor(string defaultField) : base(defaultField)
        {
        }

        protected override void ExtractUnknownQuery(Query query, IDictionary<string, WeightedSpanTerm> terms)
        {
            float boost = 1F;
            while (query is BoostQuery)
            {
                BoostQuery bq = (BoostQuery)query;
                boost *= bq.Boost;
                query = bq.Query;
            }

            if (query is CustomQuery)
            {
                ExtractWeightedTerms(terms, new TermQuery(((CustomQuery)query).term), boost);
            }
        }
    }

    public class MyQueryScorer : QueryScorer
    {
        public MyQueryScorer(Query query, string field, string defaultField) : base(query, field, defaultField)
        {
        }

        protected override WeightedSpanTermExtractor NewTermExtractor(string defaultField)
        {
            return defaultField == null ? new MyWeightedSpanTermExtractor() : new MyWeightedSpanTermExtractor(defaultField);
        }
    }

    public class CustomQuery : Query
    {
        internal readonly Term term;

        public CustomQuery(Term term)
        {
            this.term = term;
        }

        public override string ToString(string field)
        {
            return new TermQuery(term).ToString(field);
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            return new TermQuery(term);
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.ConsumeTerms(this, term);
        }

        public override int GetHashCode()
        {
            return ClassHash + Objects.GetHashCode(term);
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && Objects.Equals(term, ((CustomQuery)other).term);
        }
    }
}
