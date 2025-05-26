using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestTermQuery : LuceneTestCase
{
    public virtual void TestEquals()
    {
        QueryUtils.CheckEqual(new TermQuery(new Term("foo", "bar")), new TermQuery(new Term("foo", "bar")));
        QueryUtils.CheckUnequal(new TermQuery(new Term("foo", "bar")), new TermQuery(new Term("foo", "baz")));
        CompositeReaderContext context;
        using (MultiReader multiReader = new MultiReader())
        {
            context = multiReader.GetContext();
            IndexSearcher searcher = new IndexSearcher(context);
            QueryUtils.CheckEqual(new TermQuery(new Term("foo", "bar")), new TermQuery(new Term("foo", "bar"), TermStates.Build(searcher, new Term("foo", "bar"), true)));
        }
    }

    public virtual void TestCreateWeightDoesNotSeekIfScoresAreNotNeeded()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the term
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the field
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        FilterDirectoryReader noSeekReader = new NoSeekDirectoryReader(reader);
        IndexSearcher noSeekSearcher = new IndexSearcher(noSeekReader);
        Query query = new TermQuery(new Term("foo", "bar"));
        InvalidOperationException e = ExpectThrows(typeof(InvalidOperationException), (() => noSeekSearcher.CreateWeight(noSeekSearcher.Rewrite(query), ScoreMode.COMPLETE, 1)));
        AssertEquals("no seek", e.GetMessage());
        noSeekSearcher.CreateWeight(noSeekSearcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1); // no exception
        IndexSearcher searcher = new IndexSearcher(reader);
        // use a collector rather than searcher.count() which would just read the
        // doc freq instead of creating a scorer
        int totalHits = searcher.Search(query, DummyTotalHitCountCollector.CreateManager());
        AssertEquals(1, totalHits);
        TermQuery queryWithContext = new TermQuery(new Term("foo", "bar"), TermStates.Build(searcher, new Term("foo", "bar"), true));
        totalHits = searcher.Search(queryWithContext, DummyTotalHitCountCollector.CreateManager());
        AssertEquals(1, totalHits);
        IOUtils.Dispose(reader, w, dir);
    }

    // LUCENE-9620 Add Weight#count(LeafReaderContext)
    public virtual void TestQueryMatchesCount()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 10, 100);
        int numMatchingDocs = 0;
        for (int i = 0; i < randomNumDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new StringField("foo", "bar", Store.NO));
                numMatchingDocs++;
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query testQuery = new TermQuery(new Term("foo", "bar"));
        AssertEquals(searcher.Count(testQuery), numMatchingDocs);
        Weight weight = searcher.CreateWeight(testQuery, ScoreMode.COMPLETE, 1);
        AssertEquals(weight.Count(reader.Leaves()[0]), numMatchingDocs);
        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestGetTermStates()
    {
        // no term states:
        AssertNull(new TermQuery(new Term("foo", "bar")).GetTermStates());
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the term
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the field
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        TermQuery queryWithContext = new TermQuery(new Term("foo", "bar"), TermStates.Build(searcher, new Term("foo", "bar"), true));
        AssertNotNull(queryWithContext.GetTermStates());
        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestWithWithDifferentScoreModes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Similarity existingSimilarity = searcher.GetSimilarity();
        foreach (ScoreMode scoreMode in ScoreMode.Values())
        {
            AtomicReference<ScoreMode> scoreModeInWeight = new AtomicReference<ScoreMode>();
            AtomicBoolean scorerCalled = new AtomicBoolean();
            searcher.SetSimilarity(new AnonymousSimilarity());
            TermQuery termQuery = new AnonymousTermQuery(new Term("foo", "bar"), scoreModeInWeight);
            termQuery.CreateWeight(searcher, scoreMode, 1F);
            AssertEquals(scoreMode, scoreModeInWeight.Get());
            AssertEquals(scoreMode.NeedsScores(), scorerCalled.Get());
        }

        IOUtils.Dispose(reader, w, dir);
    }

    private sealed class AnonymousSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return existingSimilarity.ComputeNorm(state);
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            scorerCalled.Set(true);
            return existingSimilarity.Scorer(boost, collectionStats, termStats);
        }
    }

    private sealed class AnonymousTermQuery : TermQuery
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            scoreModeInWeight.Set(scoreMode);
            return base.CreateWeight(searcher, scoreMode, boost);
        }

        private readonly Org.Apache.Lucene.Index.Term t;
        private readonly AtomicReference<ScoreMode> scoreModeInWeight;
        public AnonymousTermQuery(Org.Apache.Lucene.Index.Term t, AtomicReference<ScoreMode> scoreModeInWeight) : base(t)
        {
            this.scoreModeInWeight = scoreModeInWeight;
        }
    }

    private class NoSeekDirectoryReader : FilterDirectoryReader
    {
        public NoSeekDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new NoSeekLeafReader(reader);
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new NoSeekDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    private class NoSeekLeafReader : FilterLeafReader
    {
        public NoSeekLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override Terms Terms(string field)
        {
            Terms terms = base.Terms(field);
            return terms == null ? null : new AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTerms(terms);
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
            {
                throw new InvalidOperationException("no seek");
            }

            public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
            {
                throw new InvalidOperationException("no seek");
            }

            public override void SeekExact(BytesRef term, TermState state)
            {
                throw new InvalidOperationException("no seek");
            }

            public override bool SeekExact(BytesRef text)
            {
                throw new InvalidOperationException("no seek");
            }

            public override void SeekExact(long ord)
            {
                throw new InvalidOperationException("no seek");
            }
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
        {
            public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
            {
                return new AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTermsEnum(base.GetEnumerator());
            }
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }
}