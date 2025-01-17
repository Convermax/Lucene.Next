using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Util;
public class TestQueryBuilder : LuceneTestCase
{
    public virtual void TestTerm()
    {
        TermQuery expected = new TermQuery(new Term("field", "test"));
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertEquals(expected, builder.CreateBooleanQuery("field", "test"));
    }

    public virtual void TestBoolean()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), BooleanClause.Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "bar")), BooleanClause.Occur.SHOULD);
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "foo bar"));
    }

    public virtual void TestBooleanMust()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "foo")), BooleanClause.Occur.MUST);
        expected.Add(new TermQuery(new Term("field", "bar")), BooleanClause.Occur.MUST);
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "foo bar", BooleanClause.Occur.MUST));
    }

    public virtual void TestMinShouldMatchNone()
    {
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertEquals(builder.CreateBooleanQuery("field", "one two three four"), builder.CreateMinShouldMatchQuery("field", "one two three four", 0F));
    }

    public virtual void TestMinShouldMatchAll()
    {
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertEquals(builder.CreateBooleanQuery("field", "one two three four", BooleanClause.Occur.MUST), builder.CreateMinShouldMatchQuery("field", "one two three four", 1F));
    }

    public virtual void TestMinShouldMatch()
    {
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term("field", "one")), BooleanClause.Occur.SHOULD);
        expectedB.Add(new TermQuery(new Term("field", "two")), BooleanClause.Occur.SHOULD);
        expectedB.Add(new TermQuery(new Term("field", "three")), BooleanClause.Occur.SHOULD);
        expectedB.Add(new TermQuery(new Term("field", "four")), BooleanClause.Occur.SHOULD);
        expectedB.SetMinimumNumberShouldMatch(0);
        Query expected = expectedB.Build();
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        expectedB.SetMinimumNumberShouldMatch(1);
        expected = expectedB.Build();
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.25F));
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.49F));
        expectedB.SetMinimumNumberShouldMatch(2);
        expected = expectedB.Build();
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.5F));
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.74F));
        expectedB.SetMinimumNumberShouldMatch(3);
        expected = expectedB.Build();
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.75F));
        AssertEquals(expected, builder.CreateMinShouldMatchQuery("field", "one two three four", 0.99F));
    }

    public virtual void TestPhraseQueryPositionIncrements()
    {
        PhraseQuery.Builder pqBuilder = new PhraseQuery.Builder();
        pqBuilder.Add(new Term("field", "1"), 0);
        pqBuilder.Add(new Term("field", "2"), 2);
        PhraseQuery expected = pqBuilder.Build();
        CharacterRunAutomaton stopList = new CharacterRunAutomaton(new RegExp("[sS][tT][oO][pP]").ToAutomaton());
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false, stopList);
        QueryBuilder builder = new QueryBuilder(analyzer);
        AssertEquals(expected, builder.CreatePhraseQuery("field", "1 stop 2"));
    }

    public virtual void TestEmpty()
    {
        QueryBuilder builder = new QueryBuilder(new MockAnalyzer(Random()));
        AssertNull(builder.CreateBooleanQuery("field", ""));
    }

    /// <summary>
    /// adds synonym of "dog" for "dogs", and synonym of "cavy" for "guinea pig".
    /// </summary>
    internal class MockSynonymAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, new MockSynonymFilter(tokenizer));
        }
    }

    /// <summary>
    /// simple synonyms test
    /// </summary>
    public virtual void TestSynonyms()
    {
        SynonymQuery expected = new SynonymQuery.Builder("field").AddTerm(new Term("field", "dogs")).AddTerm(new Term("field", "dog")).Build();
        QueryBuilder builder = new QueryBuilder(new MockSynonymAnalyzer());
        AssertEquals(expected, builder.CreateBooleanQuery("field", "dogs"));
        AssertEquals(expected, builder.CreatePhraseQuery("field", "dogs"));
        AssertEquals(expected, builder.CreateBooleanQuery("field", "dogs", BooleanClause.Occur.MUST));
        AssertEquals(expected, builder.CreatePhraseQuery("field", "dogs"));
    }

    /// <summary>
    /// forms multiphrase query
    /// </summary>
    public virtual void TestSynonymsPhrase()
    {
        MultiPhraseQuery.Builder expectedBuilder = new MultiPhraseQuery.Builder();
        expectedBuilder.Add(new Term("field", "old"));
        expectedBuilder.Add(new Term[] { new Term("field", "dogs"), new Term("field", "dog") });
        QueryBuilder builder = new QueryBuilder(new MockSynonymAnalyzer());
        AssertEquals(expectedBuilder.Build(), builder.CreatePhraseQuery("field", "old dogs"));
    }

    /// <summary>
    /// forms graph query
    /// </summary>
    public virtual void TestMultiWordSynonymsPhrase()
    {
        Query expected = new BooleanQuery.Builder().Add(new PhraseQuery("field", "guinea", "pig"), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("field", "cavy")), BooleanClause.Occur.SHOULD).Build();
        QueryBuilder queryBuilder = new QueryBuilder(new MockSynonymAnalyzer());
        AssertEquals(expected, queryBuilder.CreatePhraseQuery("field", "guinea pig"));
    }

    public virtual void TestMultiWordSynonymsPhraseWithSlop()
    {
        BooleanQuery expected = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().SetSlop(4).Add(new Term("field", "guinea")).Add(new Term("field", "pig")).Build(), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("field", "cavy")), BooleanClause.Occur.SHOULD).Build();
        QueryBuilder queryBuilder = new QueryBuilder(new MockSynonymAnalyzer());
        AssertEquals(expected, queryBuilder.CreatePhraseQuery("field", "guinea pig", 4));
    }

    /// <summary>
    /// forms graph query
    /// </summary>
    public virtual void TestMultiWordSynonymsBoolean()
    {
        foreach (BooleanClause.Occur occur in new BooleanClause.Occur[]
        {
            BooleanClause.Occur.SHOULD,
            BooleanClause.Occur.MUST
        }

        )
        {
            Query syn1 = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "guinea")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("field", "pig")), BooleanClause.Occur.MUST).Build();
            Query syn2 = new TermQuery(new Term("field", "cavy"));
            BooleanQuery synQuery = new BooleanQuery.Builder().Add(syn1, BooleanClause.Occur.SHOULD).Add(syn2, BooleanClause.Occur.SHOULD).Build();
            BooleanQuery expectedGraphQuery = new BooleanQuery.Builder().Add(synQuery, occur).Build();
            QueryBuilder queryBuilder = new QueryBuilder(new MockSynonymAnalyzer());
            AssertEquals(expectedGraphQuery, queryBuilder.CreateBooleanQuery("field", "guinea pig", occur));
            BooleanQuery expectedBooleanQuery = new BooleanQuery.Builder().Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "guinea pig story", occur));
            expectedBooleanQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "the")), occur).Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "the guinea pig story", occur));
            expectedBooleanQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "the")), occur).Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Add(synQuery, occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "the guinea pig story guinea pig", occur));
        }
    }

    /// <summary>
    /// forms graph query
    /// </summary>
    public virtual void TestMultiWordPhraseSynonymsBoolean()
    {
        foreach (BooleanClause.Occur occur in new BooleanClause.Occur[]
        {
            BooleanClause.Occur.SHOULD,
            BooleanClause.Occur.MUST
        }

        )
        {
            Query syn1 = new PhraseQuery.Builder().Add(new Term("field", "guinea")).Add(new Term("field", "pig")).Build();
            Query syn2 = new TermQuery(new Term("field", "cavy"));
            BooleanQuery synQuery = new BooleanQuery.Builder().Add(syn1, BooleanClause.Occur.SHOULD).Add(syn2, BooleanClause.Occur.SHOULD).Build();
            BooleanQuery expectedGraphQuery = new BooleanQuery.Builder().Add(synQuery, occur).Build();
            QueryBuilder queryBuilder = new QueryBuilder(new MockSynonymAnalyzer());
            queryBuilder.SetAutoGenerateMultiTermSynonymsPhraseQuery(true);
            AssertEquals(expectedGraphQuery, queryBuilder.CreateBooleanQuery("field", "guinea pig", occur));
            BooleanQuery expectedBooleanQuery = new BooleanQuery.Builder().Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "guinea pig story", occur));
            expectedBooleanQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "the")), occur).Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "the guinea pig story", occur));
            expectedBooleanQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "the")), occur).Add(synQuery, occur).Add(new TermQuery(new Term("field", "story")), occur).Add(synQuery, occur).Build();
            AssertEquals(expectedBooleanQuery, queryBuilder.CreateBooleanQuery("field", "the guinea pig story guinea pig", occur));
        }
    }

    protected class SimpleCJKTokenizer : Tokenizer
    {
        private CharTermAttribute termAtt;
        public SimpleCJKTokenizer() : base()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            int ch = input.Read();
            if (ch < 0)
                return false;
            ClearAttributes();
            termAtt.SetEmpty().Append((char)(ch));
            return true;
        }
    }

    private class SimpleCJKAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new SimpleCJKTokenizer());
        }
    }

    public virtual void TestCJKTerm()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        expected.Add(new TermQuery(new Term("field", "国")), BooleanClause.Occur.SHOULD);
        QueryBuilder builder = new QueryBuilder(analyzer);
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "中国"));
    }

    public virtual void TestCJKPhrase()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        PhraseQuery expected = new PhraseQuery("field", "中", "国");
        QueryBuilder builder = new QueryBuilder(analyzer);
        AssertEquals(expected, builder.CreatePhraseQuery("field", "中国"));
    }

    public virtual void TestCJKSloppyPhrase()
    {
        // individual CJK chars as terms
        SimpleCJKAnalyzer analyzer = new SimpleCJKAnalyzer();
        PhraseQuery expected = new PhraseQuery(3, "field", "中", "国");
        QueryBuilder builder = new QueryBuilder(analyzer);
        AssertEquals(expected, builder.CreatePhraseQuery("field", "中国", 3));
    }

    /// <summary>
    /// adds synonym of "國" for "国".
    /// </summary>
    protected class MockCJKSynonymFilter : TokenFilter
    {
        internal CharTermAttribute termAtt;
        internal PositionIncrementAttribute posIncAtt;
        internal bool addSynonym = false;
        public MockCJKSynonymFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (addSynonym)
            {
                // inject our synonym
                ClearAttributes();
                termAtt.SetEmpty().Append("國");
                posIncAtt.SetPositionIncrement(0);
                addSynonym = false;
                return true;
            }

            if (input.IncrementToken())
            {
                addSynonym = termAtt.ToString().Equals("国");
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    internal class MockCJKSynonymAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimpleCJKTokenizer();
            return new TokenStreamComponents(tokenizer, new MockCJKSynonymFilter(tokenizer));
        }
    }

    /// <summary>
    /// simple CJK synonym test
    /// </summary>
    public virtual void TestCJKSynonym()
    {
        SynonymQuery expected = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expected, builder.CreateBooleanQuery("field", "国"));
        AssertEquals(expected, builder.CreatePhraseQuery("field", "国"));
        AssertEquals(expected, builder.CreateBooleanQuery("field", "国", BooleanClause.Occur.MUST));
    }

    /// <summary>
    /// synonyms with default OR operator
    /// </summary>
    public virtual void TestCJKSynonymsOR()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        SynonymQuery inner = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner, BooleanClause.Occur.SHOULD);
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "中国"));
    }

    /// <summary>
    /// more complex synonyms with default OR operator
    /// </summary>
    public virtual void TestCJKSynonymsOR2()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.SHOULD);
        SynonymQuery inner = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner, BooleanClause.Occur.SHOULD);
        SynonymQuery inner2 = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner2, BooleanClause.Occur.SHOULD);
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "中国国"));
    }

    /// <summary>
    /// synonyms with default AND operator
    /// </summary>
    public virtual void TestCJKSynonymsAND()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.MUST);
        SynonymQuery inner = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner, BooleanClause.Occur.MUST);
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "中国", BooleanClause.Occur.MUST));
    }

    /// <summary>
    /// more complex synonyms with default AND operator
    /// </summary>
    public virtual void TestCJKSynonymsAND2()
    {
        BooleanQuery.Builder expected = new BooleanQuery.Builder();
        expected.Add(new TermQuery(new Term("field", "中")), BooleanClause.Occur.MUST);
        SynonymQuery inner = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner, BooleanClause.Occur.MUST);
        SynonymQuery inner2 = new SynonymQuery.Builder("field").AddTerm(new Term("field", "国")).AddTerm(new Term("field", "國")).Build();
        expected.Add(inner2, BooleanClause.Occur.MUST);
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expected.Build(), builder.CreateBooleanQuery("field", "中国国", BooleanClause.Occur.MUST));
    }

    /// <summary>
    /// forms multiphrase query
    /// </summary>
    public virtual void TestCJKSynonymsPhrase()
    {
        MultiPhraseQuery.Builder expectedBuilder = new MultiPhraseQuery.Builder();
        expectedBuilder.Add(new Term("field", "中"));
        expectedBuilder.Add(new Term[] { new Term("field", "国"), new Term("field", "國") });
        QueryBuilder builder = new QueryBuilder(new MockCJKSynonymAnalyzer());
        AssertEquals(expectedBuilder.Build(), builder.CreatePhraseQuery("field", "中国"));
        expectedBuilder.SetSlop(3);
        AssertEquals(expectedBuilder.Build(), builder.CreatePhraseQuery("field", "中国", 3));
    }

    public virtual void TestNoTermAttribute()
    {
        // Can't use MockTokenizer because it adds TermAttribute and we don't want that
        Analyzer analyzer = new AnonymousAnalyzer();
        QueryBuilder builder = new QueryBuilder(analyzer);
        AssertNull(builder.CreateBooleanQuery("field", "whatever"));
    }

    private sealed class AnonymousTokenizer : Tokenizer
    {
        internal bool wasReset = false;
        public override void Reset()
        {
            base.Reset();
            AssertFalse(wasReset);
            wasReset = true;
        }

        public override bool IncrementToken()
        {
            AssertTrue(wasReset);
            return false;
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new AnonymousTokenizer());
        }
    }

    public virtual void TestMaxBooleanClause()
    {
        int size = 34;
        CannedBinaryTokenStream.BinaryToken[] tokens = new CannedBinaryTokenStream.BinaryToken[size];
        BytesRef term1 = new BytesRef("ff");
        BytesRef term2 = new BytesRef("f");
        for (int i = 0; i < size;)
        {
            if (i % 2 == 0)
            {
                tokens[i] = new CannedBinaryTokenStream.BinaryToken(term2, 1, 1);
                tokens[i + 1] = new CannedBinaryTokenStream.BinaryToken(term1, 0, 2);
                i += 2;
            }
            else
            {
                tokens[i] = new CannedBinaryTokenStream.BinaryToken(term2, 1, 1);
                i++;
            }
        }

        QueryBuilder qb = new QueryBuilder(null);
        using (TokenStream ts = new CannedBinaryTokenStream(tokens))
        {
            ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() => qb.AnalyzeGraphBoolean("", ts, BooleanClause.Occur.MUST)));
        }

        using (TokenStream ts = new CannedBinaryTokenStream(tokens))
        {
            ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() => qb.AnalyzeGraphBoolean("", ts, BooleanClause.Occur.SHOULD)));
        }

        using (TokenStream ts = new CannedBinaryTokenStream(tokens))
        {
            ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() => qb.AnalyzeGraphPhrase(ts, "", 0)));
        }
    }

    private sealed class MockBoostTokenFilter : TokenFilter
    {
        internal readonly BoostAttribute boostAtt;
        internal readonly CharTermAttribute termAtt;
        public MockBoostTokenFilter(TokenStream input) : base(input)
        {
            boostAtt = AddAttribute<BoostAttribute>(typeof(BoostAttribute));
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken() == false)
            {
                return false;
            }

            if (termAtt.Length == 3)
            {
                boostAtt.SetBoost(0.5F);
            }

            return true;
        }
    }

    public virtual void TestTokenStreamBoosts()
    {
        Analyzer msa = new MockSynonymAnalyzer();
        Analyzer a = new AnonymousAnalyzerWrapper(msa.GetReuseStrategy(), msa);
        QueryBuilder builder = new QueryBuilder(a);
        Query q = builder.CreateBooleanQuery("field", "hot dogs");
        Query expected = new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field", "hot")), 0.5F), BooleanClause.Occur.SHOULD).Add(new SynonymQuery.Builder("field").AddTerm(new Term("field", "dogs")).AddTerm(new Term("field", "dog"), 0.5F).Build(), BooleanClause.Occur.SHOULD).Build();
        AssertEquals(expected, q);
    }

    private sealed class AnonymousAnalyzerWrapper : AnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return msa;
        }

        protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
        {
            return new TokenStreamComponents(components.GetSource(), new MockBoostTokenFilter(components.GetTokenStream()));
        }

        private readonly Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy;
        private readonly Analyzer msa;
        public AnonymousAnalyzerWrapper(Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy, Analyzer msa) : base(reuseStrategy)
        {
            this.msa = msa;
        }
    }
}