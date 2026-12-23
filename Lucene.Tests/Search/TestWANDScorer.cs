using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
using Lucene.Tests.Search;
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
using System.IO;

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestWANDScorer : LuceneTestCase
{
    public virtual void TestScalingFactor()
    {
        DoTestScalingFactor(1);
        DoTestScalingFactor(2);
        DoTestScalingFactor(MathUtils.NextDown(1F));
        DoTestScalingFactor(MathUtils.NextUp(1F));
        DoTestScalingFactor(float.Epsilon);
        DoTestScalingFactor(MathUtils.NextUp(float.Epsilon));
        DoTestScalingFactor(float.MaxValue);
        DoTestScalingFactor(MathUtils.NextDown(float.MaxValue));
        AssertEquals(WANDScorer.ScalingFactor(float.Epsilon) + 1, WANDScorer.ScalingFactor(0));
        AssertEquals(WANDScorer.ScalingFactor(float.MaxValue) - 1, WANDScorer.ScalingFactor(float.PositiveInfinity));
        // Greater scores produce lower scaling factors
        AssertTrue(WANDScorer.ScalingFactor(1F) > WANDScorer.ScalingFactor(10F));
        AssertTrue(WANDScorer.ScalingFactor(float.MaxValue) > WANDScorer.ScalingFactor(float.PositiveInfinity));
        AssertTrue(WANDScorer.ScalingFactor(0F) > WANDScorer.ScalingFactor(float.Epsilon));
    }

    private void DoTestScalingFactor(float f)
    {
        int scalingFactor = WANDScorer.ScalingFactor(f);
        float scaled = MathUtils.Scalb(f, scalingFactor);
        AssertThat(scaled, GreaterThanOrEqualTo((float)((1 << (WANDScorer.FLOAT_MANTISSA_BITS - 1)))));
        AssertThat(scaled, LessThan((float)((1 << WANDScorer.FLOAT_MANTISSA_BITS))));
    }

    public virtual void TestScaleMaxScore()
    {
        AssertEquals(1 << (WANDScorer.FLOAT_MANTISSA_BITS - 1), WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor(32F)));
        AssertEquals(1, WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor((float)Math.ScaleB(1F, 60))));
        AssertEquals(1, WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor(float.PositiveInfinity)));
    }

    private Query MaybeWrap(Query query)
    {
        if (Random().NextBoolean())
        {
            query = new BlockScoreQueryWrapper(query, TestUtil.NextInt(Random(), 2, 8));
            query = new AssertingQuery(Random(), query);
        }

        return query;
    }

    public virtual void TestBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (string value in values)
            {
                doc.Add(new StringField("foo", value, Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.SHOULD).Build(), Random().NextBoolean());
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
        ScorerSupplier ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        Scorer scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1 + 3, scorer.Score(), 0);
        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(5, scorer.GetEnumerator().NextDoc());
        AssertEquals(1 + 3, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(4);
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1 + 3, scorer.Score(), 0);
        AssertEquals(5, scorer.GetEnumerator().NextDoc());
        AssertEquals(1 + 3, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        scorer.SetMinCompetitiveScore(10);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        //  test a filtered disjunction
        query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.FILTER).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(5, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(2);
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        // Now test a filtered disjunction with a MUST_NOT
        query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(3);
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatch()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
                ScorerSupplier ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                AssertEquals(5, scorer.GetEnumerator().NextDoc());
                AssertEquals(1 + 3, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
                ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(4);
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                AssertEquals(5, scorer.GetEnumerator().NextDoc());
                AssertEquals(1 + 3, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
                ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                scorer.SetMinCompetitiveScore(10);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatchAndTailSizeCondition()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B", "B" }, new string[] { "B", "C" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "A")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "B")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "C")), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
                ScorerSupplier ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                scorer.SetMinCompetitiveScore(scorer.Score());
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatchAndNonScoringMode()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(5, scorer.GetEnumerator().NextDoc());
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMinShouldMatch()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B" }, new string[] { "C", "D" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.FILTER).Build();
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
                ScorerSupplier ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(1, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 4, scorer.Score(), 0);
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
                ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(2 + 1 + 4);
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMinShouldMatchAndNonScoringMode()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B" }, new string[] { "C", "D" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.FILTER).Build();
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_DOCS, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
                AssertEquals(1, scorer.GetEnumerator().NextDoc());
                AssertEquals(3, scorer.GetEnumerator().NextDoc());
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMustNotAndMinShouldMatch()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B", "D" }, new string[] { "C", "D" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.MUST_NOT).Build();
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
                Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                AssertEquals(4, scorer.GetEnumerator().NextDoc());
                AssertEquals(1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
                ScorerSupplier ss = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(4);
                AssertEquals(4, scorer.GetEnumerator().NextDoc());
                AssertEquals(1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMustNotAndMinShouldMatchAndNonScoringMode()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B", "D" }, new string[] { "C", "D" }))
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.MUST).Add(new TermQuery(new Term("foo", "C")), Occur.MUST_NOT).Build();
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
                AssertEquals(0, scorer.GetEnumerator().NextDoc());
                AssertEquals(4, scorer.GetEnumerator().NextDoc());
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
            }
        }
    }

    public virtual void TestRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 10; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new TermQuery(new Term("foo", Convert.ToString(start + i)))), Occur.SHOULD);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Degenerate case: all clauses produce a score of 0.
    /// </summary>
    public virtual void TestRandomWithZeroScores()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 100; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", Convert.ToString(start + i)))), 0F)), Occur.SHOULD);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test the case when some clauses produce infinite max scores.
    /// 
    /// <p>TODO: incredibly slow
    /// </summary>
    [Nightly]
    public virtual void TestRandomWithInfiniteMaxScore()
    {
        DoTestRandomSpecialMaxScore(float.PositiveInfinity);
    }

    /// <summary>
    /// Test the case when some clauses produce finite max scores, but their sum overflows.
    /// 
    /// <p>TODO: incredibly slow
    /// </summary>
    [Nightly]
    public virtual void TestRandomWithMaxScoreOverflow()
    {
        DoTestRandomSpecialMaxScore(float.MaxValue);
    }

    private void DoTestRandomSpecialMaxScore(float maxScore)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 100; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                Query subquery = new TermQuery(new Term("foo", Convert.ToString(start + i)));
                if (Random().NextBoolean())
                {
                    subquery = new MaxScoreWrapperQuery(subquery, numDocs / TestUtil.NextInt(Random(), 1, 100), maxScore);
                }

                builder.Add(subquery, Occur.SHOULD);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test advanceShallow when WAND is nested inside a conjunction with BlockScoreQueryWrapper.
    /// </summary>
    public virtual void TestRandomNestedWAND()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);

        for (int iter = 0; iter < 10; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new TermQuery(new Term("foo", Convert.ToString(start + i)))), BooleanClause.Occur.SHOULD);
            }

            Query wandQuery = new WANDScorerQuery(builder.Build(), Random().NextBoolean());

            int blockLength = TestUtil.NextInt(Random(), 2, 16);
            Query wrappedWand = new BlockScoreQueryWrapper(wandQuery, blockLength);

            int filterTerm = Random().NextInt(30);
            Query nestedQuery = new BooleanQuery.Builder().Add(wrappedWand, BooleanClause.Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), BooleanClause.Occur.MUST).Build();

            CheckHits.CheckTopScores(Random(), nestedQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private class MaxScoreWrapperScorer : FilterScorer
    {
        private readonly int maxRange;
        private readonly float maxScore;
        private int lastShallowTarget = -1;
        internal MaxScoreWrapperScorer(Scorer scorer, int maxRange, float maxScore) : base(scorer)
        {
            this.maxRange = maxRange;
            this.maxScore = maxScore;
        }

        public override int AdvanceShallow(int target)
        {
            lastShallowTarget = target;
            return @in.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            if (upTo - Math.Max(DocID(), lastShallowTarget) >= maxRange)
            {
                return maxScore;
            }

            return @in.GetMaxScore(upTo);
        }
    }

    private class MaxScoreWrapperQuery : Query
    {
        private readonly Query query;
        private readonly int maxRange;
        private readonly float maxScore;
        /// <summary>
        /// If asked for the maximum score over a range of doc IDs that is greater than or equal to
        /// maxRange, this query will return the provided maxScore.
        /// </summary>
        internal MaxScoreWrapperQuery(Query query, int maxRange, float maxScore)
        {
            this.query = query;
            this.maxRange = maxRange;
            this.maxScore = maxScore;
        }

        public override string ToString(string field)
        {
            return query.ToString(field);
        }

        public override bool Equals(Query obj)
        {
            if (SameClassAs(obj) == false)
            {
                return false;
            }

            MaxScoreWrapperQuery that = (MaxScoreWrapperQuery)(obj);
            return query.Equals(that.query) && maxRange == that.maxRange && maxScore == that.maxScore;
        }

        public override int GetHashCode()
        {
            int hash = ClassHash();
            hash = 31 * hash + query.GetHashCode();
            hash = 31 * hash + maxRange.GetHashCode();
            hash = 31 * hash + maxScore.GetHashCode();
            return hash;
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query rewritten = query.Rewrite(indexSearcher);
            if (rewritten != query)
            {
                return new MaxScoreWrapperQuery(rewritten, maxRange, maxScore);
            }

            return base.Rewrite(indexSearcher);
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            var weight = query.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(this, weight);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                return new MaxScoreWrapperScorer(supplier[leadCost], this.pclass.maxRange, this.pclass.maxScore);
            }

            public override long Cost()
            {
                return supplier.Cost();
            }

            private readonly MaxScoreWrapperQuery pclass;
            private readonly ScorerSupplier supplier;
            public AnonymousScorerSupplier(MaxScoreWrapperQuery pclass, ScorerSupplier supplier)
            {
                this.pclass = pclass;
                this.supplier = supplier;
            }
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                ScorerSupplier supplier = weight.ScorerSupplier(context);
                if (supplier == null)
                {
                    return null;
                }

                return new AnonymousScorerSupplier(pclass, supplier);
            }

            private readonly Lucene.Search.Weight weight;
            private readonly MaxScoreWrapperQuery pclass;
            public AnonymousFilterWeight(MaxScoreWrapperQuery pclass, Lucene.Search.Weight weight) : base(weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }
    }

    private class WANDScorerQuery : Query
    {
        private readonly BooleanQuery query;
        private readonly bool doBlocks;
        internal WANDScorerQuery(BooleanQuery query, bool doBlocks)
        {
            if (Asserts.Enabled && !(query.Clauses().Count == query.GetClauses(Occur.SHOULD).Count))
                throw new InvalidOperationException("This test utility query is only used to create WANDScorer for disjunctions.");
            this.query = query;
            this.doBlocks = doBlocks;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(query, this, searcher, scoreMode, boost);
        }

        private sealed class AnonymousWeight : Weight
        {
            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                // no-ops
                return null;
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                BooleanWeight weight = (BooleanWeight)(this.pclass.query.CreateWeight(searcher, scoreMode, boost));
                IList<Scorer> optionalScorers = weight.weightedClauses.Stream().Map(((wc) => wc.weight)).Map(((w) =>
                {
                    try
                    {
                        return w.ScorerSupplier(context);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                })).Filter(Objects.NonNull).Map(((ss) =>
                {
                    try
                    {
                        return ss[long.MaxValue];
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                })).ToList();
                Scorer scorer;
                if (optionalScorers.Count > 0)
                {
                    scorer = new WANDScorer(optionalScorers, this.pclass.query.GetMinimumNumberShouldMatch(), scoreMode, this.pclass.doBlocks ? long.MaxValue : 0L);
                }
                else
                {
                    scorer = weight.Scorer(context);
                    if (scorer == null)
                        return null;
                }

                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            private readonly Lucene.Search.Query query;
            private readonly WANDScorerQuery pclass;
            private readonly IndexSearcher searcher;
            private readonly ScoreMode scoreMode;
            private readonly float boost;
            public AnonymousWeight(Lucene.Search.Query query, WANDScorerQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
            {
                this.query = query;
                this.pclass = pclass;
                this.searcher = searcher;
                this.scoreMode = scoreMode;
                this.boost = boost;
            }
        }

        public override string ToString(string field)
        {
            return "WANDScorerQuery";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && query.Equals(((TestWANDScorer.WANDScorerQuery)(other)).query);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + query.GetHashCode();
        }
    }
}