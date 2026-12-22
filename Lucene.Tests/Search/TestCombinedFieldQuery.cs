using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestCombinedFieldQuery : LuceneTestCase
{
    public virtual void TestInvalid()
    {
        CombinedFieldQuery.Builder builder = new CombinedFieldQuery.Builder("foo");
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => builder.AddField("foo", 0.5F)));
        AssertEquals(exc.GetMessage(), "weight must be greater or equal to 1");
    }

    public virtual void TestRewrite()
    {
        CombinedFieldQuery.Builder builder = new CombinedFieldQuery.Builder("foo");
        IndexReader reader = new MultiReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query actual = searcher.Rewrite(builder.Build());
        AssertEquals(MatchNoDocsQuery.INSTANCE, actual);
        builder.AddField("field", 1F);
        Query query = builder.Build();
        actual = searcher.Rewrite(builder.Build());
        AssertEquals(query, actual);
    }

    public virtual void TestEqualsAndHashCode()
    {
        CombinedFieldQuery query1 = new CombinedFieldQuery.Builder("value").AddField("field1").AddField("field2").Build();
        CombinedFieldQuery query2 = new CombinedFieldQuery.Builder("value").AddField("field1").AddField("field2", 1.3F).Build();
        AssertNotEquals(query1, query2);
        AssertNotEquals(query1.GetHashCode(), query2.GetHashCode());
        CombinedFieldQuery query3 = new CombinedFieldQuery.Builder("value").AddField("field3").AddField("field4").Build();
        AssertNotEquals(query1, query3);
        AssertNotEquals(query1.GetHashCode(), query2.GetHashCode());
        CombinedFieldQuery duplicateQuery1 = new CombinedFieldQuery.Builder("value").AddField("field1").AddField("field2").Build();
        AssertEquals(query1, duplicateQuery1);
        AssertEquals(query1.GetHashCode(), duplicateQuery1.GetHashCode());
    }

    public virtual void TestToString()
    {
        CombinedFieldQuery.Builder builder = new CombinedFieldQuery.Builder("bar");
        AssertEquals("CombinedFieldQuery(()(bar))", builder.Build().ToString());
        builder.AddField("foo", 1F);
        AssertEquals("CombinedFieldQuery((foo)(bar))", builder.Build().ToString());
        builder.AddField("title", 3F);
        AssertEquals("CombinedFieldQuery((foo title^3.0)(bar))", builder.Build().ToString());
    }

    public virtual void TestSameScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "a", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("g", "a", Field.Store.NO));
        for (int i = 0; i < 10; ++i)
        {
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("a").AddField("f", 1F).AddField("g", 1F).Build();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(Math.Min(reader.NumDocs(), int.MaxValue), int.MaxValue);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        AssertEquals(new TotalHits(11, TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
        // All docs must have the same score
        for (int i = 0; i < topDocs.scoreDocs.Length; ++i)
        {
            AssertEquals(topDocs.scoreDocs[0].score, topDocs.scoreDocs[i].score, 0.0F);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestScoringWithMultipleFieldTermsMatch()
    {
        int numMatchDoc = RandomIntBetween(100, 500);
        int numHits = RandomIntBetween(1, 100);
        int boost1 = Math.Max(1, Random().NextInt(5));
        int boost2 = Math.Max(1, Random().NextInt(5));
        Lucene.Store.Directory dir = NewDirectory();
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        // adding potentially matching doc
        for (int i = 0; i < numMatchDoc; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int freqA = Random().NextInt(20) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            freqA = Random().NextInt(20) + 1;
            if (RandomBoolean())
            {
                for (int j = 0; j < freqA; j++)
                {
                    doc.Add(new TextField("a", "foo" + j, Field.Store.NO));
                }
            }

            freqA = Random().NextInt(20) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "zoo", Field.Store.NO));
            }

            int freqB = Random().NextInt(20) + 1;
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "zoo", Field.Store.NO));
            }

            freqB = Random().NextInt(20) + 1;
            if (RandomBoolean())
            {
                for (int j = 0; j < freqB; j++)
                {
                    doc.Add(new TextField("b", "zoo" + j, Field.Store.NO));
                }
            }

            int freqC = Random().NextInt(20) + 1;
            for (int j = 0; j < freqC; j++)
            {
                doc.Add(new TextField("c", "bla" + j, Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a", (float)(boost1)).AddField("b", (float)(boost2)).Build();
        CollectorManager<TopScoreDocCollector, TopDocs> completeManager = new TopScoreDocCollectorManager(numHits, int.MaxValue);
        searcher.Search(query, completeManager);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNormsDisabled()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("a", "value", Field.Store.NO));
        doc.Add(new StringField("b", "value", Field.Store.NO));
        doc.Add(new TextField("c", "value", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("a", "value", Field.Store.NO));
        doc.Add(new TextField("c", "value", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Similarity searchSimilarity = RandomCompatibleSimilarity();
        searcher.SetSimilarity(searchSimilarity);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, 10);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("value").AddField("a", 1.0F).AddField("b", 1.0F).Build();
        TopDocs topDocs = searcher.Search(query, collectorManager);
        AssertEquals(new TotalHits(2, TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
        CombinedFieldQuery invalidQuery = new CombinedFieldQuery.Builder("value").AddField("b", 1.0F).AddField("c", 1.0F).Build();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => searcher.Search(invalidQuery, collectorManager)));
        AssertTrue(e.GetMessage().Contains("requires norms to be consistent across fields"));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCopyField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int numMatch = AtLeast(10);
        int boost1 = Math.Max(1, Random().NextInt(5));
        int boost2 = Math.Max(1, Random().NextInt(5));
        for (int i = 0; i < numMatch; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new TextField("a", "baz", Field.Store.NO));
                doc.Add(new TextField("b", "baz", Field.Store.NO));
                for (int k = 0; k < boost1 + boost2; k++)
                {
                    doc.Add(new TextField("ab", "baz", Field.Store.NO));
                }

                w.AddDocument(doc);
                doc.Clear();
            }

            int freqA = Random().NextInt(5) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            int freqB = Random().NextInt(5) + 1;
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "foo", Field.Store.NO));
            }

            int freqAB = freqA * boost1 + freqB * boost2;
            for (int j = 0; j < freqAB; j++)
            {
                doc.Add(new TextField("ab", "foo", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a", (float)(boost1)).AddField("b", (float)(boost2)).Build();
        CheckExpectedHits(searcher, numMatch, query, new TermQuery(new Term("ab", "foo")));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCopyFieldWithSingleField()
    {
        Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir());
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int boost = Math.Max(1, Random().NextInt(5));
        int numMatch = AtLeast(10);
        for (int i = 0; i < numMatch; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int freqA = Random().NextInt(5) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            int freqB = freqA * boost;
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "foo", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a", (float)(boost)).Build();
        CheckExpectedHits(searcher, numMatch, query, new TermQuery(new Term("b", "foo")));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCopyFieldWithMissingFields()
    {
        Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir());
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int boost1 = Math.Max(1, Random().NextInt(5));
        int boost2 = Math.Max(1, Random().NextInt(5));
        int numMatch = AtLeast(10);
        for (int i = 0; i < numMatch; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int freqA = Random().NextInt(5) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            // Choose frequencies such that sometimes we don't add field B
            int freqB = Random().NextInt(3);
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "foo", Field.Store.NO));
            }

            int freqAB = freqA * boost1 + freqB * boost2;
            for (int j = 0; j < freqAB; j++)
            {
                doc.Add(new TextField("ab", "foo", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a", (float)(boost1)).AddField("b", (float)(boost2)).Build();
        CheckExpectedHits(searcher, numMatch, query, new TermQuery(new Term("ab", "foo")));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private static Similarity RandomCompatibleSimilarity()
    {
        return RandomPicks.RandomFrom(Random(), DummyArrays.AsList<Similarity>(new BM25Similarity(), new BooleanSimilarity(), new ClassicSimilarity(), new LMDirichletSimilarity(), new LMJelinekMercerSimilarity(0.1F)));
    }

    private void CheckExpectedHits(IndexSearcher searcher, int numHits, Query firstQuery, Query secondQuery)
    {
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(numHits, int.MaxValue);
        TopDocs firstTopDocs = searcher.Search(firstQuery, collectorManager);
        AssertEquals(numHits, firstTopDocs.totalHits.value);
        collectorManager = new TopScoreDocCollectorManager(numHits, int.MaxValue);
        TopDocs secondTopDocs = searcher.Search(secondQuery, collectorManager);
        CheckHits.CheckEqual(firstQuery, secondTopDocs.scoreDocs, firstTopDocs.scoreDocs);
    }

    public virtual void TestDocWithNegativeNorms()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(new NegativeNormSimilarity());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        string queryString = "foo";
        Lucene.Document.Document doc = new Lucene.Document.Document();
        // both fields must contain tokens that match the query string "foo"
        doc.Add(new TextField("f", "foo", Field.Store.NO));
        doc.Add(new TextField("g", "foo baz", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BM25Similarity());
        CombinedFieldQuery query = new CombinedFieldQuery.Builder(queryString).AddField("f").AddField("g").Build();
        TopDocs topDocs = searcher.Search(query, 10);
        CheckHits.CheckDocIds("queried docs do not match", new int[] { 0 }, topDocs.scoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultipleDocsNegativeNorms()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(new NegativeNormSimilarity());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        string queryString = "foo";
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new TextField("f", "foo", Field.Store.NO));
        doc0.Add(new TextField("g", "foo baz", Field.Store.NO));
        w.AddDocument(doc0);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        // add another match on the query string to the second doc
        doc1.Add(new TextField("f", "foo is foo", Field.Store.NO));
        doc1.Add(new TextField("g", "foo baz", Field.Store.NO));
        w.AddDocument(doc1);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BM25Similarity());
        CombinedFieldQuery query = new CombinedFieldQuery.Builder(queryString).AddField("f").AddField("g").Build();
        TopDocs topDocs = searcher.Search(query, 10);
        // Return doc1 ahead of doc0 since its tf is higher
        CheckHits.CheckDocIds("queried docs do not match", new int[] { 1, 0 }, topDocs.scoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class NegativeNormSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return -128;
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            return new BM25Similarity().Scorer(boost, fieldStats, termStats);
        }
    }

    public virtual void TestOverrideFieldStats()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        Similarity similarity = RandomCompatibleSimilarity();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int numMatch = AtLeast(10);
        for (int i = 0; i < numMatch; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new TextField("a", "baz", Field.Store.NO));
                doc.Add(new TextField("b", "baz", Field.Store.NO));
                for (int k = 0; k < 2; k++)
                {
                    doc.Add(new TextField("ab", "baz", Field.Store.NO));
                }

                w.AddDocument(doc);
                doc.Clear();
            }

            int freqA = Random().NextInt(5) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            int freqB = Random().NextInt(5) + 1;
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "foo", Field.Store.NO));
            }

            int freqAB = freqA + freqB;
            for (int j = 0; j < freqAB; j++)
            {
                doc.Add(new TextField("ab", "foo", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        int extraMaxDoc = RandomIntBetween(0, 10);
        int extraDocCount = RandomIntBetween(0, extraMaxDoc);
        int extraSumDocFreq = extraDocCount + RandomIntBetween(0, 10);
        int extraSumTotalTermFreqA = extraSumDocFreq + RandomIntBetween(0, 10);
        int extraSumTotalTermFreqB = extraSumDocFreq + RandomIntBetween(0, 10);
        int extraSumTotalTermFreqAB = extraSumTotalTermFreqA + extraSumTotalTermFreqB;
        IndexSearcher searcher = new AnonymousIndexSearcher(reader, extraSumTotalTermFreqA, extraSumTotalTermFreqB, extraSumTotalTermFreqAB, extraMaxDoc, extraDocCount, extraSumDocFreq);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a").AddField("b").Build();
        CheckExpectedHits(searcher, numMatch, query, new TermQuery(new Term("ab", "foo")));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public override FieldStats FieldStats(string field)
        {
            FieldStats shardStatistics = base.FieldStats(field);
            int extraSumTotalTermFreq;
            if (field.Equals("a"))
            {
                extraSumTotalTermFreq = extraSumTotalTermFreqA;
            }
            else if (field.Equals("b"))
            {
                extraSumTotalTermFreq = extraSumTotalTermFreqB;
            }
            else if (field.Equals("ab"))
            {
                extraSumTotalTermFreq = extraSumTotalTermFreqAB;
            }
            else
            {
                throw new InvalidOperationException("should never be called");
            }

            return new FieldStats(field, shardStatistics.maxDoc + extraMaxDoc, shardStatistics.docCount + extraDocCount, shardStatistics.sumTotalTermFreq + extraSumTotalTermFreq, shardStatistics.sumDocFreq + extraSumDocFreq);
        }

        private readonly IndexReader reader;
        private readonly int extraSumTotalTermFreqA;
        private readonly int extraSumTotalTermFreqB;
        private readonly int extraSumTotalTermFreqAB;
        private readonly int extraMaxDoc;
        private readonly int extraDocCount;
        private readonly int extraSumDocFreq;
        public AnonymousIndexSearcher(IndexReader reader, int extraSumTotalTermFreqA, int extraSumTotalTermFreqB, int extraSumTotalTermFreqAB, int extraMaxDoc, int extraDocCount, int extraSumDocFreq) : base(reader)
        {
            this.reader = reader;
            this.extraSumTotalTermFreqA = extraSumTotalTermFreqA;
            this.extraSumTotalTermFreqB = extraSumTotalTermFreqB;
            this.extraSumTotalTermFreqAB = extraSumTotalTermFreqAB;
            this.extraMaxDoc = extraMaxDoc;
            this.extraDocCount = extraDocCount;
            this.extraSumDocFreq = extraSumDocFreq;
        }
    }

    public virtual void TestNextDocsAndScores()
    {
        int numMatchDoc = RandomIntBetween(100, 500);
        int boost1 = Math.Max(1, Random().NextInt(5));
        int boost2 = Math.Max(1, Random().NextInt(5));
        Lucene.Store.Directory dir = NewDirectory();
        Similarity similarity = RandomCompatibleSimilarity();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetSimilarity(similarity);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        // adding potentially matching doc
        for (int i = 0; i < numMatchDoc; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int freqA = Random().NextInt(20) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "foo", Field.Store.NO));
            }

            freqA = Random().NextInt(20) + 1;
            if (RandomBoolean())
            {
                for (int j = 0; j < freqA; j++)
                {
                    doc.Add(new TextField("a", "foo" + j, Field.Store.NO));
                }
            }

            freqA = Random().NextInt(20) + 1;
            for (int j = 0; j < freqA; j++)
            {
                doc.Add(new TextField("a", "zoo", Field.Store.NO));
            }

            int freqB = Random().NextInt(20) + 1;
            for (int j = 0; j < freqB; j++)
            {
                doc.Add(new TextField("b", "zoo", Field.Store.NO));
            }

            freqB = Random().NextInt(20) + 1;
            if (RandomBoolean())
            {
                for (int j = 0; j < freqB; j++)
                {
                    doc.Add(new TextField("b", "zoo" + j, Field.Store.NO));
                }
            }

            int freqC = Random().NextInt(20) + 1;
            for (int j = 0; j < freqC; j++)
            {
                doc.Add(new TextField("c", "bla" + j, Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader reader = GetOnlyLeafReader(w.GetReader());
        IndexSearcher searcher = NewSearcher(reader, false);
        searcher.SetSimilarity(similarity);
        CombinedFieldQuery query = new CombinedFieldQuery.Builder("foo").AddField("a", (float)(boost1)).AddField("b", (float)(boost2)).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.TOP_SCORES, 1F);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        Bits liveDocs = context.Reader().GetLiveDocs();
        Scorer scorer1 = weight.Scorer(context);
        Scorer scorer2 = weight.Scorer(context);
        scorer1.GetEnumerator().NextDoc();
        scorer2.GetEnumerator().NextDoc();
        DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
        while (true)
        {
            int curDoc = scorer2.GetEnumerator().DocID();
            int upTo = TestUtil.NextInt(Random(), curDoc, (int)(Math.Min(int.MaxValue, curDoc + 512L)));
            scorer1.NextDocsAndScores(upTo, liveDocs, buffer);
            AssertEquals(buffer.size == 0, curDoc >= upTo);
            for (int i = 0; i < buffer.size; ++i)
            {
                while (liveDocs != null && liveDocs[scorer2.GetEnumerator().DocID()] == false)
                {
                    scorer2.GetEnumerator().NextDoc();
                }

                AssertEquals(scorer2.GetEnumerator().DocID(), buffer.docs[i]);
                AssertEquals(scorer2.Score(), buffer.features[i], 0F);
                scorer2.GetEnumerator().NextDoc();
            }

            AssertEquals(scorer2.GetEnumerator().DocID(), scorer1.GetEnumerator().DocID());
            if (scorer1.GetEnumerator().DocID() == DocIdSetIterator.NO_MORE_DOCS)
            {
                break;
            }
        }

        Scorer scorer3 = weight.Scorer(context);
        scorer3.GetEnumerator().NextDoc();
        scorer3.NextDocsAndScores(DocIdSetIterator.NO_MORE_DOCS, new Bits.MatchNoBits(context.Reader().MaxDoc()), buffer);
        AssertEquals(0, buffer.size);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}