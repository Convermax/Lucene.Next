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
            QueryUtils.CheckUnequal(new TermQuery(new Term("foo", "bar")), new TermQuery(new Term("foo", "bar"), TermStates.Build(searcher, new Term("foo", "bar"), true)));
        }
    }

    public virtual void TestCreateWeightDoesNotSeekIfScoresAreNotNeeded()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the term
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the field
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = w.GetReader();
        FilterDirectoryReader noSeekReader = new NoSeekDirectoryReader(reader);
        IndexSearcher noSeekSearcher = new IndexSearcher(noSeekReader);
        Query query = new TermQuery(new Term("foo", "bar"));
        InvalidOperationException e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => noSeekSearcher.CreateWeight(noSeekSearcher.Rewrite(query), ScoreMode.COMPLETE, 1)));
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 10, 100);
        int numMatchingDocs = 0;
        for (int i = 0; i < randomNumDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new StringField("foo", "bar", Field.Store.NO));
                numMatchingDocs++;
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = w.GetReader();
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the term
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        // segment that does not contain the field
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        TermQuery queryWithContext = new TermQuery(new Term("foo", "bar"), TermStates.Build(searcher, new Term("foo", "bar"), true));
        AssertNotNull(queryWithContext.GetTermStates());
        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestWithWithDifferentScoreModes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // segment that contains the term
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        w.AddDocument(doc);
        w.GetReader().Dispose();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Similarity existingSimilarity = searcher.GetSimilarity();
        foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
        {
            AtomicReference<ScoreMode> scoreModeInWeight = new AtomicReference();
            AtomicBoolean scorerCalled = new AtomicBoolean();
            searcher.SetSimilarity(new AnonymousSimilarity(existingSimilarity, scorerCalled));
            TermQuery termQuery = new AnonymousTermQuery(new Term("foo", "bar"), scoreModeInWeight);
            termQuery.CreateWeight(searcher, scoreMode, 1F);
            AssertEquals(scoreMode, (ScoreMode) scoreModeInWeight.Get());
            AssertEquals(scoreMode.NeedsScores(), scorerCalled.Get());
        }

        IOUtils.Dispose(reader, w, dir);
    }

    private sealed class AnonymousSimilarity : Similarity
    {
        private Similarity existingSimilarity;
        private AtomicBoolean scorerCalled;

        public AnonymousSimilarity(Similarity existingSimilarity, AtomicBoolean scorerCalled)
        {
            this.existingSimilarity = existingSimilarity;
            this.scorerCalled = scorerCalled;
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            return existingSimilarity.ComputeNorm(state);
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            scorerCalled.Set(true);
            return existingSimilarity.Scorer(boost, fieldStats, termStats);
        }
    }

    private sealed class AnonymousTermQuery : TermQuery
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            scoreModeInWeight.Set((int)scoreMode);
            return base.CreateWeight(searcher, scoreMode, boost);
        }

        private readonly Lucene.Index.Term t;
        private readonly AtomicInt32 scoreModeInWeight;
        public AnonymousTermQuery(Lucene.Index.Term t, AtomicInt32 scoreModeInWeight) : base(t)
        {
            this.scoreModeInWeight = scoreModeInWeight;
        }
    }

    private class NoSeekDirectoryReader : FilterDirectoryReader
    {
        public NoSeekDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new NoSeekLeafReader(reader);
            }
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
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
            return terms == null ? null : new AnonymousLuceneIndexFilterLeafReaderFilterTerms(terms);
        }

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum : Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(TermsEnum @in) : base(@in)
            {
            }

            public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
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

        private sealed class AnonymousLuceneIndexFilterLeafReaderFilterTerms : Lucene.Index.FilterLeafReader.FilterTerms
        {
            public AnonymousLuceneIndexFilterLeafReaderFilterTerms(Terms @in) : base(@in)
            {
            }

            public override Lucene.Index.TermsEnum GetEnumerator()
            {
                return new AnonymousLuceneIndexFilterLeafReaderFilterTermsEnum(base.GetEnumerator());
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