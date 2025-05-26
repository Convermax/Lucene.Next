using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestSimilarityProvider : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory directory;
    private Org.Apache.Lucene.Index.DirectoryReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        PerFieldSimilarityWrapper sim = new ExampleSimilarityProvider();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetSimilarity(sim);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewTextField("foo", "", Field.Store.NO);
        doc.Add(field);
        Org.Apache.Lucene.Document.Field field2 = NewTextField("bar", "", Field.Store.NO);
        doc.Add(field2);
        field.SetStringValue("quick brown fox");
        field2.SetStringValue("quick brown fox");
        iw.AddDocument(doc);
        field.SetStringValue("jumps over lazy brown dog");
        field2.SetStringValue("jumps over lazy brown dog");
        iw.AddDocument(doc);
        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
        searcher.SetSimilarity(sim);
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public virtual void TestBasics()
    {
        // sanity check of norms writer
        // TODO: generalize
        NumericDocValues fooNorms = MultiDocValues.GetNormValues(reader, "foo");
        NumericDocValues barNorms = MultiDocValues.GetNormValues(reader, "bar");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, fooNorms.NextDoc());
            AssertEquals(i, barNorms.NextDoc());
            AssertFalse(fooNorms.LongValue() == barNorms.LongValue());
        }

        // sanity check of searching
        TopDocs foodocs = searcher.Search(new TermQuery(new Term("foo", "brown")), 10);
        AssertTrue(foodocs.totalHits.Value() > 0);
        TopDocs bardocs = searcher.Search(new TermQuery(new Term("bar", "brown")), 10);
        AssertTrue(bardocs.totalHits.Value() > 0);
        AssertTrue(foodocs.scoreDocs[0].score < bardocs.scoreDocs[0].score);
    }

    private class ExampleSimilarityProvider : PerFieldSimilarityWrapper
    {
        private Similarity sim1 = new Sim1();
        private Similarity sim2 = new Sim2();
        public override Similarity Get(string field)
        {
            if (field.Equals("foo"))
            {
                return sim1;
            }
            else
            {
                return sim2;
            }
        }
    }

    private class Sim1 : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 1;
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            return new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer();
        }

        private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return 1;
            }
        }
    }

    private class Sim2 : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 10;
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            return new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer1();
        }

        private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer1 : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return 10;
            }
        }
    }
}