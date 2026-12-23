using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Mlt;
public class TestMoreLikeThis : LuceneTestCase
{
    private static readonly string SHOP_TYPE = "type";
    private static readonly string FOR_SALE = "weSell";
    private static readonly string NOT_FOR_SALE = "weDontSell";
    private static readonly int MIN_DOC_FREQ = 0;
    private static readonly int MIN_WORD_LEN = 1;
    private static readonly int MIN_TERM_FREQ = 1;
    private Lucene.Store.Directory directory;
    private IndexReader reader;
    private IndexSearcher searcher;
    private MoreLikeThis mlt;
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        // Add series of docs with specific information for MoreLikeThis
        AddDoc(writer, "text", "lucene");
        AddDoc(writer, "text", "lucene release");
        AddDoc(writer, "text", "apache");
        AddDoc(writer, "text", "apache lucene");
        // one more time to increase the doc frequencies
        AddDoc(writer, "text", "lucene2");
        AddDoc(writer, "text", "lucene2 release2");
        AddDoc(writer, "text", "apache2");
        AddDoc(writer, "text", "apache2 lucene2");
        AddDoc(writer, "text2", "lucene2");
        AddDoc(writer, "text2", "lucene2 release2");
        AddDoc(writer, "text2", "apache2");
        AddDoc(writer, "text2", "apache2 lucene2");
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
        analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        mlt = this.GetDefaultMoreLikeThis(reader);
    }

    private MoreLikeThis GetDefaultMoreLikeThis(IndexReader reader)
    {
        MoreLikeThis mlt = new MoreLikeThis(reader);
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        mlt.SetAnalyzer(analyzer);
        mlt.SetMinDocFreq(MIN_DOC_FREQ);
        mlt.SetMinTermFreq(MIN_TERM_FREQ);
        mlt.SetMinWordLen(MIN_WORD_LEN);
        return mlt;
    }
    public override void Dispose()
    {
        analyzer.Dispose();
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    private void AddDoc(RandomIndexWriter writer, string fieldName, string text)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField(fieldName, text, Field.Store.YES));
        writer.AddDocument(doc);
    }

    private void AddDoc(RandomIndexWriter writer, string fieldName, string[] texts)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        foreach (string text in texts)
        {
            doc.Add(NewTextField(fieldName, text, Field.Store.YES));
        }

        writer.AddDocument(doc);
    }

    public virtual void TestSmallSampleFromCorpus()
    {
        // add series of docs with terms of decreasing df
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 1980; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("text", "filler", Field.Store.YES));
            writer.AddDocument(doc);
        }

        for (int i = 0; i < 18; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("one_percent", "all", Field.Store.YES));
            writer.AddDocument(doc);
        }

        for (int i = 0; i < 2; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("one_percent", "all", Field.Store.YES));
            doc.Add(NewTextField("one_percent", "tenth", Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        // setup MLT query
        MoreLikeThis mlt = new MoreLikeThis(reader);
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        mlt.SetAnalyzer(analyzer);
        mlt.SetMaxQueryTerms(3);
        mlt.SetMinDocFreq(1);
        mlt.SetMinTermFreq(1);
        mlt.SetMinWordLen(1);
        mlt.SetFieldNames(new string[] { "one_percent" });
        BooleanQuery query = (BooleanQuery)(mlt.Like("one_percent", new System.IO.StringReader("tenth tenth all")));
        IList<BooleanClause> clauses = query.Clauses();
        AssertTrue(clauses.Count == 2);
        Term term = ((TermQuery)(clauses[0].query)).GetTerm();
        AssertTrue(term.Text().Equals("all"));
        term = ((TermQuery)(clauses[1].query)).GetTerm();
        AssertTrue(term.Text().Equals("tenth"));
        query = (BooleanQuery)(mlt.Like("one_percent", new System.IO.StringReader("tenth all all")));
        clauses = query.Clauses();
        AssertTrue(clauses.Count == 2);
        term = ((TermQuery)(clauses[0].query)).GetTerm();
        AssertTrue(term.Text().Equals("all"));
        term = ((TermQuery)(clauses[1].query)).GetTerm();
        AssertTrue(term.Text().Equals("tenth"));
        // clean up
        reader.Dispose();
        dir.Dispose();
        analyzer.Dispose();
    }

    public virtual void TestBoostFactor()
    {
        Dictionary<string, float> originalValues = GetOriginalValues();
        mlt.SetFieldNames(new string[] { "text" });
        mlt.SetBoost(true);
        // this mean that every term boost factor will be multiplied by this
        // number
        float boostFactor = 5;
        mlt.SetBoostFactor(boostFactor);
        BooleanQuery query = (BooleanQuery)(mlt.Like("text", new System.IO.StringReader("lucene release")));
        ICollection<BooleanClause> clauses = query.Clauses();
        AssertEquals("Expected " + originalValues.Count + " clauses.", originalValues.Count, clauses.Count);
        foreach (BooleanClause clause in clauses)
        {
            BoostQuery bq = (BoostQuery)(clause.query);
            TermQuery tq = (TermQuery)(bq.GetQuery());
            float termBoost = originalValues[tq.GetTerm().Text()];
            AssertNotNull("Expected term " + tq.GetTerm().Text(), termBoost);
            float totalBoost = termBoost * boostFactor;
            AssertEquals("Expected boost of " + totalBoost + " for term '" + tq.GetTerm().Text() + "' got " + bq.GetBoost(), totalBoost, bq.GetBoost(), 0.0001);
        }
    }

    private Dictionary<string, float> GetOriginalValues()
    {
        Dictionary<string, float> originalValues = new Dictionary<string, float>();
        mlt.SetFieldNames(new string[] { "text" });
        mlt.SetBoost(true);
        BooleanQuery query = (BooleanQuery)(mlt.Like("text", new System.IO.StringReader("lucene release")));
        ICollection<BooleanClause> clauses = query.Clauses();
        foreach (BooleanClause clause in clauses)
        {
            BoostQuery bq = (BoostQuery)(clause.query);
            TermQuery tq = (TermQuery)(bq.GetQuery());
            originalValues.Put(tq.GetTerm().Text(), bq.GetBoost());
        }

        return originalValues;
    }

    // LUCENE-3326
    public virtual void TestMultiFields()
    {
        mlt.SetFieldNames(new string[] { "text", "foobar" });
        mlt.Like("foobar", new System.IO.StringReader("this is a test"));
    }

    // LUCENE-5725
    public virtual void TestMultiValues()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false);
        mlt.SetAnalyzer(analyzer);
        mlt.SetFieldNames(new string[] { "text" });
        BooleanQuery query = (BooleanQuery)(mlt.Like("text", new System.IO.StringReader("lucene"), new System.IO.StringReader("lucene release"), new System.IO.StringReader("apache"), new System.IO.StringReader("apache lucene")));
        ICollection<BooleanClause> clauses = query.Clauses();
        AssertEquals("Expected 2 clauses only!", 2, clauses.Count);
        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            AssertTrue(DummyArrays.AsList(new Term("text", "lucene"), new Term("text", "apache")).Contains(term));
        }
    }

    public virtual void TestSeedDocumentMap_minTermFrequencySet_shouldBuildQueryAccordingToCorrectTermFrequencies()
    {
        mlt.SetMinTermFreq(3);
        string mltField1 = "text";
        string mltField2 = "text2";
        mlt.SetFieldNames(new string[] { mltField1, mltField2 });
        Dictionary<string, ICollection<object>> seedDocument = new Dictionary<string, ICollection<object>>();
        string textValue = "apache apache lucene lucene lucene";
        seedDocument.Put(mltField1, DummyArrays.AsList<object>(textValue));
        seedDocument.Put(mltField2, DummyArrays.AsList<object>(textValue));
        BooleanQuery query = (BooleanQuery)(mlt.Like(seedDocument));
        ICollection<BooleanClause> clauses = query.Clauses();
        AssertEquals("Expected 1 clauses only!", 1, clauses.Count);
        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            AssertEquals(new Term(mltField1, "lucene"), term);
        }

        analyzer.Dispose();
    }

    public virtual void TestSeedDocumentMap_minTermFrequencySetMltFieldSet_shouldBuildQueryAccordingToCorrectTermFrequenciesAndField()
    {
        mlt.SetMinTermFreq(3);
        string mltField = "text";
        mlt.SetFieldNames(new string[] { mltField });
        Dictionary<string, ICollection<object>> seedDocument = new Dictionary<string, ICollection<object>>();
        string sampleField2 = "text2";
        string textValue1 = "apache apache lucene lucene";
        string textValue2 = "apache2 apache2 lucene2 lucene2 lucene2";
        seedDocument.Put(mltField, DummyArrays.AsList<object>(textValue1));
        seedDocument.Put(sampleField2, DummyArrays.AsList<object>(textValue2));
        BooleanQuery query = (BooleanQuery)(mlt.Like(seedDocument));
        ICollection<BooleanClause> clauses = query.Clauses();
        HashSet<Term> unexpectedTerms = new HashSet<Term>();
        unexpectedTerms.Add(new Term(mltField, "apache")); // Term Frequency < Minimum Accepted Term Frequency
        unexpectedTerms.Add(new Term(mltField, "lucene")); // Term Frequency < Minimum Accepted Term Frequency
        unexpectedTerms.Add(new Term(mltField, "apache2")); // Term Frequency < Minimum Accepted Term Frequency
        // Wrong Field
        unexpectedTerms.Add(new Term(mltField, "lucene2"));
        // None of the Not Expected terms is in the query
        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            AssertFalse("Unexpected term '" + term + "' found in query terms", unexpectedTerms.Contains(term));
        }

        AssertEquals("Expected 0 clauses only!", 0, clauses.Count);
        analyzer.Dispose();
    }

    public virtual void TestSeedDocumentMap_queryFieldsSet_shouldBuildQueryFromSpecifiedFieldnamesOnly()
    {
        mlt.SetMinTermFreq(2);
        string mltField = "text";
        mlt.SetFieldNames(new string[] { mltField });
        Dictionary<string, ICollection<object>> seedDocument = new Dictionary<string, ICollection<object>>();
        string notMltField = "text2";
        string textValue1 = "apache apache lucene lucene";
        string textValue2 = "apache2 apache2 lucene2 lucene2 lucene2";
        seedDocument.Put(mltField, DummyArrays.AsList<object>(textValue1));
        seedDocument.Put(notMltField, DummyArrays.AsList<object>(textValue2));
        HashSet<Term> expectedTerms = new HashSet<Term>();
        expectedTerms.Add(new Term(mltField, "apache"));
        expectedTerms.Add(new Term(mltField, "lucene"));
        HashSet<Term> unexpectedTerms = new HashSet<Term>();
        unexpectedTerms.Add(new Term(mltField, "apache2"));
        unexpectedTerms.Add(new Term(mltField, "lucene2"));
        unexpectedTerms.Add(new Term(notMltField, "apache2"));
        unexpectedTerms.Add(new Term(notMltField, "lucene2"));
        BooleanQuery query = (BooleanQuery)(mlt.Like(seedDocument));
        ICollection<BooleanClause> clauses = query.Clauses();
        HashSet<Term> clausesTerms = new HashSet<Term>();
        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            clausesTerms.Add(term);
        }

        AssertEquals("Expected 2 clauses only!", 2, clauses.Count);
        // None of the Not Expected terms is in the query
        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            AssertFalse("Unexpected term '" + term + "' found in query terms", unexpectedTerms.Contains(term));
        }

        // All of the Expected terms are in the query
        foreach (Term expectedTerm in expectedTerms)
        {
            AssertTrue("Expected term '" + expectedTerm + "' is not found in query terms", clausesTerms.Contains(expectedTerm));
        }
    }

    // just basic equals/hashcode etc
    public virtual void TestMoreLikeThisQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Query query = new MoreLikeThisQuery("this is a test", new string[] { "text" }, analyzer, "text");
        QueryUtils.Check(Random(), query, searcher);
        analyzer.Dispose();
    }

    public virtual void TestTopN()
    {
        int numDocs = 100;
        int topN = 25;
        // add series of docs with terms of decreasing df
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < numDocs; i++)
        {
            AddDoc(writer, "text", GenerateStrSeq(0, i + 1));
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        // setup MLT query
        mlt = this.GetDefaultMoreLikeThis(reader);
        mlt.SetMaxQueryTerms(topN);
        mlt.SetFieldNames(new string[] { "text" });
        // perform MLT query
        string likeText = "";
        foreach (string text in GenerateStrSeq(0, numDocs))
        {
            likeText += text + " ";
        }

        BooleanQuery query = (BooleanQuery)(mlt.Like("text", new System.IO.StringReader(likeText)));
        // check best terms are topN of highest idf
        ICollection<BooleanClause> clauses = query.Clauses();
        AssertEquals("Expected " + topN + " clauses only!", topN, clauses.Count);
        Term[] expectedTerms = new Term[topN];
        int idx = 0;
        foreach (string text in GenerateStrSeq(numDocs - topN, topN))
        {
            expectedTerms[idx++] = new Term("text", text);
        }

        foreach (BooleanClause clause in clauses)
        {
            Term term = ((TermQuery)(clause.query)).GetTerm();
            AssertTrue(DummyArrays.AsList(expectedTerms).Contains(term));
        }

        // clean up
        reader.Dispose();
        dir.Dispose();
        analyzer.Dispose();
    }

    private string[] GenerateStrSeq(int from, int size)
    {
        string[] generatedStrings = new string[size];
        for (int i = 0; i < generatedStrings.Length; i++)
        {
            generatedStrings[i] = Convert.ToString(from + i);
        }

        return generatedStrings;
    }

    private int AddShopDoc(RandomIndexWriter writer, string type, string[] weSell, string[] weDontSell)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField(SHOP_TYPE, type, Field.Store.YES));
        foreach (string item in weSell)
        {
            doc.Add(NewTextField(FOR_SALE, item, Field.Store.YES));
        }

        foreach (string item in weDontSell)
        {
            doc.Add(NewTextField(NOT_FOR_SALE, item, Field.Store.YES));
        }

        writer.AddDocument(doc);
        return writer.GetDocStats().numDocs - 1;
    }

    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7161")]
    public virtual void TestMultiFieldShouldReturnPerFieldBooleanQuery()
    {
        IndexReader reader = null;
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        try
        {
            int maxQueryTerms = 25;
            string[] itShopItemForSale = new string[]
            {
                "watch",
                "ipod",
                "asrock",
                "imac",
                "macbookpro",
                "monitor",
                "keyboard",
                "mouse",
                "speakers"
            };
            string[] itShopItemNotForSale = new string[]
            {
                "tie",
                "trousers",
                "shoes",
                "skirt",
                "hat"
            };
            string[] clothesShopItemForSale = new string[]
            {
                "tie",
                "trousers",
                "shoes",
                "skirt",
                "hat"
            };
            string[] clothesShopItemNotForSale = new string[]
            {
                "watch",
                "ipod",
                "asrock",
                "imac",
                "macbookpro",
                "monitor",
                "keyboard",
                "mouse",
                "speakers"
            };
            // add series of shop docs
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
            for (int i = 0; i < 300; i++)
            {
                AddShopDoc(writer, "it", itShopItemForSale, itShopItemNotForSale);
            }

            for (int i = 0; i < 300; i++)
            {
                AddShopDoc(writer, "clothes", clothesShopItemForSale, clothesShopItemNotForSale);
            }

            // Input Document is a clothes shop
            int inputDocId = AddShopDoc(writer, "clothes", clothesShopItemForSale, clothesShopItemNotForSale);
            reader = writer.GetReader();
            writer.Dispose();
            // setup MLT query
            MoreLikeThis mlt = this.GetDefaultMoreLikeThis(reader);
            mlt.SetMaxQueryTerms(maxQueryTerms);
            mlt.SetFieldNames(new string[] { FOR_SALE, NOT_FOR_SALE });
            // perform MLT query
            BooleanQuery query = (BooleanQuery)(mlt.Like(inputDocId));
            ICollection<BooleanClause> clauses = query.Clauses();
            ICollection<BooleanClause> expectedClothesShopClauses = new List<BooleanClause>();
            foreach (string itemForSale in clothesShopItemForSale)
            {
                BooleanClause booleanClause = new BooleanClause(new TermQuery(new Term(FOR_SALE, itemForSale)), BooleanClause.Occur.SHOULD);
                expectedClothesShopClauses.Add(booleanClause);
            }

            foreach (string itemNotForSale in clothesShopItemNotForSale)
            {
                BooleanClause booleanClause = new BooleanClause(new TermQuery(new Term(NOT_FOR_SALE, itemNotForSale)), BooleanClause.Occur.SHOULD);
                expectedClothesShopClauses.Add(booleanClause);
            }

            foreach (BooleanClause expectedClause in expectedClothesShopClauses)
            {
                AssertTrue(clauses.Contains(expectedClause));
            }
        }
        finally
        {
            // clean up
            if (reader != null)
            {
                reader.Dispose();
            }

            dir.Dispose();
            analyzer.Dispose();
        }
    }

    public virtual void TestCustomFrequency()
    {
        // define an analyzer with delimited term frequency, e.g. "foo|2 bar|3"
        Analyzer analyzer = new AnonymousAnalyzer();
        mlt.SetAnalyzer(analyzer);
        mlt.SetFieldNames(new string[] { "text" });
        mlt.SetBoost(true);
        double boost10 = ((BooleanQuery)(mlt.Like("text", new System.IO.StringReader("lucene|10 release|1")))).Clauses().Stream().Map(v=>v.query).Map(v=>(BoostQuery)v).Filter(((x) => ((TermQuery)(x.GetQuery())).GetTerm().Text().Equals("lucene"))).MapToDouble(v=>v.GetBoost()).Sum();
        double boost1 = ((BooleanQuery)(mlt.Like("text", new System.IO.StringReader("lucene|1 release|1")))).Clauses().Stream().Map(v=>v.query).Map(v=>(BoostQuery)v).Filter(((x) => ((TermQuery)(x.GetQuery())).GetTerm().Text().Equals("lucene"))).MapToDouble(v=>v.GetBoost()).Sum();
        // mlt should use the custom frequencies provided by the analyzer so "lucene|10" should be
        // boosted more than "lucene|1"
        AssertTrue(String.Format(Locale.ROOT, "{0} should be grater than {1}", boost10, boost1), boost10 > boost1);
    } // TODO: add tests for the MoreLikeThisQuery

    private sealed class AnonymousTokenFilter : TokenFilter
    {
        internal readonly CharTermAttribute termAtt;
        internal readonly TermFrequencyAttribute tfAtt;

        public AnonymousTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            tfAtt = AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                char[] buffer = termAtt.Buffer;
                int length = termAtt.Length;
                for (int i = 0; i < length; i++)
                {
                    if (buffer[i] == '|')
                    {
                        termAtt.SetLength(i);
                        i++;
                        tfAtt.SetTermFrequency(ArrayUtil.ParseInt(buffer, i, length - i));
                        return true;
                    }
                }

                return true;
            }

            return false;
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false, 100);
            MockTokenFilter filter = new MockTokenFilter(tokenizer, MockTokenFilter.EMPTY_STOPSET);
            return new TokenStreamComponents(tokenizer, AddCustomTokenFilter(filter));
        }

        internal TokenStream AddCustomTokenFilter(TokenStream input)
        {
            return new AnonymousTokenFilter(input);
        }
    }
}