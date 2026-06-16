using Lucene.Document;
using Lucene.Expressions;
using Lucene.Expressions.Js;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Function;
public class TestFunctionScoreQuery : FunctionTestSetup
{
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    [BeforeClass]
    public static void BeforeClass()
    {
        CreateIndex(true);
        reader = DirectoryReader.Open(dir);
        searcher = new IndexSearcher(reader);
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
    }

    public virtual void TestEqualities()
    {
        Query q1 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "a")), DoubleValuesSource.Constant(1));
        Query q2 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "b")), DoubleValuesSource.Constant(1));
        Query q3 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "b")), DoubleValuesSource.Constant(2));
        Query q4 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "b")), DoubleValuesSource.Constant(2));
        QueryUtils.Check(q1);
        QueryUtils.CheckUnequal(q1, q3);
        QueryUtils.CheckUnequal(q1, q2);
        QueryUtils.CheckUnequal(q2, q3);
        QueryUtils.CheckEqual(q3, q4);
        Query bq1 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TEXT_FIELD, "a")), DoubleValuesSource.Constant(2));
        QueryUtils.Check(bq1);
        Query bq2 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TEXT_FIELD, "a")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckUnequal(bq1, bq2);
        Query bq3 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TEXT_FIELD, "b")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckUnequal(bq1, bq3);
        QueryUtils.CheckUnequal(bq2, bq3);
        Query bq4 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TEXT_FIELD, "b")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckEqual(bq3, bq4);
        Query qq1 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TEXT_FIELD, "a")), new TermQuery(new Term(TEXT_FIELD, "z")), 0.1F);
        QueryUtils.Check(qq1);
        Query qq2 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TEXT_FIELD, "a")), new TermQuery(new Term(TEXT_FIELD, "z")), 0.2F);
        QueryUtils.CheckUnequal(qq1, qq2);
        Query qq3 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TEXT_FIELD, "b")), new TermQuery(new Term(TEXT_FIELD, "z")), 0.1F);
        QueryUtils.CheckUnequal(qq1, qq3);
        QueryUtils.CheckUnequal(qq2, qq3);
        Query qq4 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TEXT_FIELD, "a")), new TermQuery(new Term(TEXT_FIELD, "zz")), 0.1F);
        QueryUtils.CheckUnequal(qq1, qq4);
        QueryUtils.CheckUnequal(qq2, qq4);
        QueryUtils.CheckUnequal(qq3, qq4);
        Query qq5 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TEXT_FIELD, "a")), new TermQuery(new Term(TEXT_FIELD, "z")), 0.1F);
        QueryUtils.CheckEqual(qq1, qq5);
    }

    // FunctionQuery equivalent
    public virtual void TestSimpleSourceScore()
    {
        FunctionScoreQuery q = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "first")), DoubleValuesSource.FromIntField(INT_FIELD));
        QueryUtils.Check(Random(), q, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            4,
            7,
            9
        };
        TopDocs docs = searcher.Search(q, 4);
        AssertEquals(expectedDocs.Length, docs.totalHits.Value());
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(docs.scoreDocs[i].doc, expectedDocs[i]);
        }
    }

    // CustomScoreQuery and BoostedQuery equivalent
    public virtual void TestScoreModifyingSource()
    {
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term(TEXT_FIELD, "first")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term(TEXT_FIELD, "text")), BooleanClause.Occur.SHOULD).Build();
        TopDocs plain = searcher.Search(bq, 1);
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByValue(bq, DoubleValuesSource.FromIntField("iii"));
        QueryUtils.Check(Random(), fq, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            4,
            7,
            9,
            8,
            12
        };
        TopDocs docs = searcher.Search(fq, 5);
        AssertEquals(plain.totalHits.Value(), docs.totalHits.Value());
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], docs.scoreDocs[i].doc);
        }

        Explanation expl = searcher.Explain(fq, 4);
        AssertTrue(expl.ToString().Contains("first"));
        AssertTrue(expl.ToString().Contains("iii"));
    }

    // BoostingQuery equivalent
    public virtual void TestCombiningMultipleQueryScores()
    {
        TermQuery q = new TermQuery(new Term(TEXT_FIELD, "text"));
        TopDocs plain = searcher.Search(q, 1);
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByQuery(q, new TermQuery(new Term(TEXT_FIELD, "rechecking")), 100F);
        QueryUtils.Check(Random(), fq, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            6,
            1,
            0,
            2,
            8
        };
        TopDocs docs = searcher.Search(fq, 20);
        AssertEquals(plain.totalHits.Value(), docs.totalHits.Value());
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], docs.scoreDocs[i].doc);
        }

        Explanation expl = searcher.Explain(fq, 6);
        AssertTrue(expl.ToString().Contains("rechecking"));
        AssertTrue(expl.ToString().Contains("text"));
    }

    // check boosts with non-distributive score source
    public virtual void TestBoostsAreAppliedLast()
    {
        SimpleBindings bindings = new SimpleBindings();
        bindings.Add("score", DoubleValuesSource.SCORES);
        Expression expr = JavascriptCompiler.Compile("ln(score + 4)");
        Query q1 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "text")), expr.GetDoubleValuesSource(bindings));
        TopDocs plain = searcher.Search(q1, 5);
        Query boosted = new BoostQuery(q1, 2);
        TopDocs afterboost = searcher.Search(boosted, 5);
        AssertEquals(plain.totalHits.Value(), afterboost.totalHits.Value());
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(plain.scoreDocs[i].doc, afterboost.scoreDocs[i].doc);
            AssertEquals(plain.scoreDocs[i].score, afterboost.scoreDocs[i].score / 2, 0.0001);
        }
    }

    public virtual void TestTruncateNegativeScores()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", -2));
        w.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, DoubleValuesSource.FromLongField("foo"));
        QueryUtils.Check(Random(), q, searcher);
        Explanation expl = searcher.Explain(q, 0);
        AssertEquals(0, expl.GetValue().DoubleValue(), 0F);
        AssertTrue(expl.ToString(), expl.GetDetails()[0].GetDescription().Contains("truncated score"));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNaN()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", BitConverter.DoubleToInt64Bits(double.NaN)));
        w.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, DoubleValuesSource.FromDoubleField("foo"));
        QueryUtils.Check(Random(), q, searcher);
        Explanation expl = searcher.Explain(q, 0);
        AssertEquals(0, expl.GetValue().DoubleValue(), 0F);
        AssertTrue(expl.ToString(), expl.GetDetails()[0].GetDescription().Contains("NaN is an illegal score"));
        reader.Dispose();
        dir.Dispose();
    }

    // check access to the score source of a functionScoreQuery
    public virtual void TestAccessToValueSource()
    {
        FunctionScoreQuery q1 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "a")), DoubleValuesSource.Constant(31));
        Query q2 = new FunctionScoreQuery(q1.GetWrappedQuery(), q1.GetSource());
        QueryUtils.Check(q2);
        QueryUtils.CheckEqual(q2, q1);
        FunctionScoreQuery q3 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "first")), DoubleValuesSource.FromIntField(INT_FIELD));
        Query q4 = new FunctionScoreQuery(q3.GetWrappedQuery(), q3.GetSource());
        QueryUtils.CheckEqual(q3, q4);
        SimpleBindings bindings = new SimpleBindings();
        bindings.Add("score", DoubleValuesSource.SCORES);
        Expression expr = JavascriptCompiler.Compile("ln(score + 4)");
        FunctionScoreQuery q5 = new FunctionScoreQuery(new TermQuery(new Term(TEXT_FIELD, "text")), expr.GetDoubleValuesSource(bindings));
        Query q6 = new FunctionScoreQuery(q5.GetWrappedQuery(), q5.GetSource());
        QueryUtils.CheckEqual(q5, q6);
    }

    public virtual void TestScoreMode()
    {
        // Value Source doesn't need scores
        AssertInnerScoreMode(ScoreMode.COMPLETE_NO_SCORES, ScoreMode.COMPLETE, DoubleValuesSource.FromDoubleField("foo"));
        AssertInnerScoreMode(ScoreMode.COMPLETE_NO_SCORES, ScoreMode.COMPLETE_NO_SCORES, DoubleValuesSource.FromDoubleField("foo"));
        AssertInnerScoreMode(ScoreMode.COMPLETE_NO_SCORES, ScoreMode.TOP_SCORES, DoubleValuesSource.FromDoubleField("foo"));
        // Value Source needs scores
        AssertInnerScoreMode(ScoreMode.COMPLETE, ScoreMode.COMPLETE, DoubleValuesSource.SCORES);
        AssertInnerScoreMode(ScoreMode.COMPLETE_NO_SCORES, ScoreMode.COMPLETE_NO_SCORES, DoubleValuesSource.SCORES);
        AssertInnerScoreMode(ScoreMode.COMPLETE, ScoreMode.TOP_SCORES, DoubleValuesSource.SCORES);
    }

    private void AssertInnerScoreMode(ScoreMode expectedScoreMode, ScoreMode inputScoreMode, DoubleValuesSource valueSource)
    {
        AtomicReference<ScoreMode> scoreModeInWeight = new AtomicReference();
        Query innerQ = new AnonymousTermQuery(new Term(TEXT_FIELD, "a"), scoreModeInWeight);
        FunctionScoreQuery fq = new FunctionScoreQuery(innerQ, valueSource);
        fq.CreateWeight(searcher, inputScoreMode, 1F);
        AssertEquals(expectedScoreMode, scoreModeInWeight.Get());
    }

    private sealed class AnonymousTermQuery : TermQuery
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            scoreModeInWeight.Set(scoreMode);
            return base.CreateWeight(searcher, scoreMode, boost);
        }

        private readonly Lucene.Index.Term t;
        private readonly AtomicReference<ScoreMode> scoreModeInWeight;
        public AnonymousTermQuery(Lucene.Index.Term t, AtomicReference<ScoreMode> scoreModeInWeight) : base(t)
        {
            this.scoreModeInWeight = scoreModeInWeight;
        }
    }

    /// <summary>
    /// The FunctionScoreQuery's Scorer score() is going to be called twice for the same doc.
    /// </summary>
    public virtual void TestScoreCalledTwice()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
            Lucene.Index.IndexWriter indexWriter = new Lucene.Index.IndexWriter(dir, conf);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("ExampleText", "periodic function", Field.Store.NO));
            doc.Add(new TextField("ExampleText", "plot of the original function", Field.Store.NO));
            indexWriter.AddDocument(doc);
            indexWriter.Commit();
            indexWriter.Dispose();
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                Query q = new TermQuery(new Term("ExampleText", "function"));
                q = FunctionScoreQuery.BoostByQuery(q, new PhraseQuery(1, "ExampleText", "function", "plot"), 2);
                q = FunctionScoreQuery.BoostByValue(q, DoubleValuesSource.SCORES);
                AssertEquals(1, new IndexSearcher(reader).Search(q, 10).totalHits.Value());
            }
        }
    }

    // Weight#count is delegated to the inner weight
    public virtual void TestQueryMatchesCount()
    {
        TermQuery query = new TermQuery(new Term(TEXT_FIELD, "first"));
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByValue(query, DoubleValuesSource.FromIntField("iii"));
        int searchCount = searcher.Count(fq);
        Weight weight = searcher.CreateWeight(fq, ScoreMode.COMPLETE, 1);
        int weightCount = 0;
        foreach (LeafReaderContext leafReaderContext in reader.Leaves())
        {
            weightCount += weight.Count(leafReaderContext);
        }

        AssertEquals(searchCount, weightCount);
    }
}