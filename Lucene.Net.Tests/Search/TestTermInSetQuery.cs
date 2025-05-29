using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class TestTermInSetQuery : LuceneTestCase
{
    public virtual void TestAllDocsInFieldTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        string field = "f";
        BytesRef denseTerm = new BytesRef(TestUtil.RandomAnalysisString(Random(), 10, true));
        HashSet<BytesRef> randomTerms = new HashSet();
        while (randomTerms.Count < AbstractMultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD)
        {
            randomTerms.Add(new BytesRef(TestUtil.RandomAnalysisString(Random(), 10, true)));
        }

        if (!(randomTerms.Count == AbstractMultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD))
            Debug.Fail("randomTerms.Count==AbstractMultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD");
        BytesRef[] otherTerms = new BytesRef[randomTerms.Count];
        int idx = 0;
        foreach (BytesRef term in randomTerms)
        {
            otherTerms[idx++] = term;
        }

        // Every doc with a value for `field` will contain `denseTerm`:
        int numDocs = 10 * otherTerms.Length;
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField(field, denseTerm, Store.NO));
            BytesRef sparseTerm = otherTerms[i % otherTerms.Length];
            doc.Add(new StringField(field, sparseTerm, Store.NO));
            iw.AddDocument(doc);
        }

        // Make sure there are some docs in the index that don't contain a value for the field at all:
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("foo", "bar", Store.NO));
        }

        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        IList<BytesRef> queryTerms = DummyArrays.Stream(otherTerms).Collect(Collectors.ToList());
        queryTerms.Add(denseTerm);
        TermInSetQuery query = new TermInSetQuery(field, queryTerms);
        TopDocs topDocs = searcher.Search(query, numDocs);
        AssertEquals(numDocs, topDocs.totalHits.Value());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDuel()
    {
        int iters = AtLeast(2);
        string field = "f";
        for (int iter = 0; iter < iters; ++iter)
        {
            IList<BytesRef> allTerms = new List();
            int numTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 10));
            for (int i = 0; i < numTerms; ++i)
            {
                string value = TestUtil.RandomAnalysisString(Random(), 10, true);
                allTerms.Add(NewBytesRef(value));
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(10000);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                BytesRef term = allTerms[Random().NextInt(allTerms.Count)];
                doc.Add(new StringField(field, term, Store.NO));
                // Also include a doc values field with a skip-list so we can test doc-value rewrite as
                // well:
                doc.Add(SortedSetDocValuesField.IndexedField(field, term));
                iw.AddDocument(doc);
            }

            if (numTerms > 1 && Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term(field, allTerms[0])));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            if (reader.NumDocs() == 0)
            {
                // may occasionally happen if all documents got the same term
                IOUtils.Dispose(reader, dir);
                continue;
            }

            for (int i = 0; i < 100; ++i)
            {
                float boost = Random().NextFloat() * 10;
                int numQueryTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 8));
                IList<BytesRef> queryTerms = new List();
                for (int j = 0; j < numQueryTerms; ++j)
                {
                    queryTerms.Add(allTerms[Random().NextInt(allTerms.Count)]);
                }

                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                foreach (BytesRef t in queryTerms)
                {
                    bq.Add(new TermQuery(new Term(field, t)), Occur.SHOULD);
                }

                Query q1 = new ConstantScoreQuery(bq.Build());
                Query q2 = new TermInSetQuery(field, queryTerms);
                Query q3 = new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, field, queryTerms);
                AssertSameMatches(searcher, new BoostQuery(q1, boost), new BoostQuery(q2, boost), true);
                AssertSameMatches(searcher, new BoostQuery(q1, boost), new BoostQuery(q3, boost), false);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestReturnsNullScoreSupplier()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                for (char ch = 'a'; ch <= 'z'; ch++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new KeywordField("id", Character.ToString(ch), Field.Store.YES));
                    doc.Add(new KeywordField("content", Character.ToString(ch), Field.Store.YES));
                    writer.AddDocument(doc);
                }
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(directory))
            {
                IList<BytesRef> terms = new List();
                for (char ch = 'a'; ch <= 'z'; ch++)
                {
                    terms.Add(NewBytesRef(Character.ToString(ch)));
                }

                Query query2 = new TermInSetQuery("content", terms);
                {
                    // query1 doesn't match any documents
                    Query query1 = new TermInSetQuery("id", List.Of(NewBytesRef("aaa"), NewBytesRef("bbb")));
                    BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
                    queryBuilder.Add(query1, Occur.FILTER);
                    queryBuilder.Add(query2, Occur.FILTER);
                    Query boolQuery = queryBuilder.Build();
                    IndexSearcher searcher = new IndexSearcher(reader);
                    LeafReaderContext ctx = reader.Leaves()[0];
                    Weight weight1 = searcher.CreateWeight(searcher.Rewrite(query1), ScoreMode.COMPLETE, 1);
                    ScorerSupplier scorerSupplier1 = weight1.ScorerSupplier(ctx);
                    // as query1 doesn't match any documents, its scorerSupplier must be null
                    AssertNull(scorerSupplier1);
                    Weight weight = searcher.CreateWeight(searcher.Rewrite(boolQuery), ScoreMode.COMPLETE, 1);
                    // scorerSupplier of a bool query where query1 is mandatory must be null
                    ScorerSupplier scorerSupplier = weight.ScorerSupplier(ctx);
                    AssertNull(scorerSupplier);
                }

                {
                    // query1 matches some documents
                    Query query1 = new TermInSetQuery("id", List.Of(NewBytesRef("aaa"), NewBytesRef("bbb"), NewBytesRef("b")));
                    BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
                    queryBuilder.Add(query1, Occur.FILTER);
                    queryBuilder.Add(query2, Occur.FILTER);
                    Query boolQuery = queryBuilder.Build();
                    IndexSearcher searcher = new IndexSearcher(reader);
                    LeafReaderContext ctx = reader.Leaves()[0];
                    Weight weight1 = searcher.CreateWeight(searcher.Rewrite(query1), ScoreMode.COMPLETE, 1);
                    ScorerSupplier scorerSupplier1 = weight1.ScorerSupplier(ctx);
                    // as query1 matches some documents, its scorerSupplier must not be null
                    AssertNotNull(scorerSupplier1);
                    Weight weight = searcher.CreateWeight(searcher.Rewrite(boolQuery), ScoreMode.COMPLETE, 1);
                    // scorerSupplier of a bool query where query1 is mandatory must not be null
                    ScorerSupplier scorerSupplier = weight.ScorerSupplier(ctx);
                    AssertNotNull(scorerSupplier);
                }
            }
        }
    }

    /// <summary>
    /// Make sure the doc values skipper isn't making the incorrect assumption that the min/max terms
    /// from a TermInSetQuery don't form a continuous range.
    /// </summary>
    public virtual void TestSkipperOptimizationGapAssumption()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // Index the first 10,000 docs all with the term "b" to get some skip list blocks with the range
        // [b, b]:
        for (int i = 0; i < 10000; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            BytesRef term = new BytesRef("b");
            doc.Add(new SortedSetDocValuesField("field", term));
            doc.Add(SortedSetDocValuesField.IndexedField("idx_field", term));
            iw.AddDocument(doc);
        }

        // Index a couple more docs with terms "a" and "c":
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        BytesRef term = new BytesRef("a");
        doc.Add(new SortedSetDocValuesField("field", term));
        doc.Add(SortedSetDocValuesField.IndexedField("idx_field", term));
        iw.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        term = new BytesRef("c");
        doc.Add(new SortedSetDocValuesField("field", term));
        doc.Add(SortedSetDocValuesField.IndexedField("idx_field", term));
        iw.AddDocument(doc);
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        // Our query is for (or "a" "c") which should use a skip-list optimization to exclude blocks of
        // documents that fall outside the range [a, c]. We want to test that they don't incorrectly do
        // the inverse and include all docs in a block that fall within [a, c] (which is why we have
        // blocks of only "b" docs up-front):
        IList<BytesRef> queryTerms = List.Of(new BytesRef("a"), new BytesRef("c"));
        Query q1 = new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, "field", queryTerms);
        Query q2 = new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, "idx_field", queryTerms);
        AssertSameMatches(searcher, q1, q2, false);
        reader.Dispose();
        dir.Dispose();
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        int maxDoc = searcher.GetIndexReader().MaxDoc();
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        AssertEquals(td1.totalHits.Value(), td2.totalHits.Value());
        for (int i = 0; i < td1.scoreDocs.Length; ++i)
        {
            AssertEquals(td1.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            if (scores)
            {
                AssertEquals(td1.scoreDocs[i].score, td2.scoreDocs[i].score, 10E-7);
            }
        }
    }

    public virtual void TestHashCodeAndEquals()
    {
        int num = AtLeast(100);
        IList<BytesRef> terms = new List();
        HashSet<BytesRef> uniqueTerms = new HashSet();
        for (int i = 0; i < num; i++)
        {
            string @string = TestUtil.RandomRealisticUnicodeString(Random());
            terms.Add(NewBytesRef(@string));
            uniqueTerms.Add(NewBytesRef(@string));
            TermInSetQuery left = new TermInSetQuery("field", uniqueTerms);
            Collections.Shuffle(terms, Random());
            TermInSetQuery right = new TermInSetQuery("field", terms);
            AssertEquals(right, left);
            AssertEquals(right.GetHashCode(), left.GetHashCode());
            if (uniqueTerms.Count > 1)
            {
                IList<BytesRef> asList = new List(uniqueTerms);
                asList.Remove(0);
                TermInSetQuery notEqual = new TermInSetQuery("field", asList);
                AssertFalse(left.Equals(notEqual));
                AssertFalse(right.Equals(notEqual));
            }
        }

        TermInSetQuery tq1 = new TermInSetQuery("thing", List.Of(NewBytesRef("apple")));
        TermInSetQuery tq2 = new TermInSetQuery("thing", List.Of(NewBytesRef("orange")));
        AssertFalse(tq1.GetHashCode() == tq2.GetHashCode());
        // different fields with the same term should have differing hashcodes
        tq1 = new TermInSetQuery("thing", List.Of(NewBytesRef("apple")));
        tq2 = new TermInSetQuery("thing2", List.Of(NewBytesRef("apple")));
        AssertFalse(tq1.GetHashCode() == tq2.GetHashCode());
    }

    public virtual void TestSimpleEquals()
    {
        // Two terms with the same hash code
        AssertEquals("AaAaBB".GetHashCode(), "BBBBBB".GetHashCode());
        TermInSetQuery left = new TermInSetQuery("id", List.Of(NewBytesRef("AaAaAa"), NewBytesRef("AaAaBB")));
        TermInSetQuery right = new TermInSetQuery("id", List.Of(NewBytesRef("AaAaAa"), NewBytesRef("BBBBBB")));
        AssertFalse(left.Equals(right));
    }

    public virtual void TestToString()
    {
        TermInSetQuery termsQuery = new TermInSetQuery("field1", List.Of(NewBytesRef("a"), NewBytesRef("b"), NewBytesRef("c")));
        AssertEquals("field1:(a b c)", termsQuery.ToString());
    }

    public virtual void TestDedup()
    {
        Query query1 = new TermInSetQuery("foo", List.Of(NewBytesRef("bar")));
        Query query2 = new TermInSetQuery("foo", List.Of(NewBytesRef("bar"), NewBytesRef("bar")));
        QueryUtils.CheckEqual(query1, query2);
    }

    public virtual void TestOrderDoesNotMatter()
    {
        // order of terms if different
        Query query1 = new TermInSetQuery("foo", List.Of(NewBytesRef("bar"), NewBytesRef("baz")));
        Query query2 = new TermInSetQuery("foo", List.Of(NewBytesRef("baz"), NewBytesRef("bar")));
        QueryUtils.CheckEqual(query1, query2);
    }

    public virtual void TestRamBytesUsed()
    {
        IList<BytesRef> terms = new List();
        int numTerms = 10000 + Random().NextInt(1000);
        for (int i = 0; i < numTerms; ++i)
        {
            terms.Add(NewBytesRef(RandomStrings.RandomUnicodeOfLength(Random(), 10)));
        }

        TermInSetQuery query = new TermInSetQuery("f", terms);
        long actualRamBytesUsed = RamUsageTester.RamUsed(query);
        long expectedRamBytesUsed = query.RamBytesUsed();
        // error margin within 5%
        AssertEquals((double)(expectedRamBytesUsed), (double)(actualRamBytesUsed), actualRamBytesUsed / 20.D);
    }

    private class TermsCountingDirectoryReaderWrapper : FilterDirectoryReader
    {
        private readonly AtomicInt32 counter;
        public TermsCountingDirectoryReaderWrapper(Org.Apache.Lucene.Index.DirectoryReader @in, AtomicInt32 counter) : base(@in, new TermsCountingSubReaderWrapper(counter))
        {
            this.counter = counter;
        }

        private class TermsCountingSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            private readonly AtomicInt32 counter;
            public TermsCountingSubReaderWrapper(AtomicInt32 counter)
            {
                this.counter = counter;
            }

            public override LeafReader Wrap(LeafReader reader)
            {
                return new TermsCountingLeafReaderWrapper(reader, counter);
            }
        }

        private class TermsCountingLeafReaderWrapper : FilterLeafReader
        {
            private readonly AtomicInt32 counter;
            public TermsCountingLeafReaderWrapper(LeafReader @in, AtomicInt32 counter) : base(@in)
            {
                this.counter = counter;
            }

            public override Terms Terms(string field)
            {
                Terms terms = base.Terms(field);
                if (terms == null)
                {
                    return null;
                }

                return new AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTerms(terms, this);
            }

            private sealed class AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
            {
                public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
                {
                    this.pclass.counter.IncrementAndGet();
                    return base.GetEnumerator();
                }

                private readonly Org.Apache.Lucene.Index.Terms terms;
                private readonly TermsCountingLeafReaderWrapper pclass;
                public AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterTerms(Org.Apache.Lucene.Index.Terms terms, TermsCountingLeafReaderWrapper pclass) : base(terms)
                {
                    this.terms = terms;
                    this.pclass = pclass;
                }
            }

            public override CacheHelper GetCoreCacheHelper()
            {
                return null;
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return null;
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new TermsCountingDirectoryReaderWrapper(@in, counter);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    public virtual void TestPullOneTermsEnum()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "1", Store.NO));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        w.Dispose();
        AtomicInt32 counter = new AtomicInt32();
        Org.Apache.Lucene.Index.DirectoryReader wrapped = new TermsCountingDirectoryReaderWrapper(reader, counter);
        IList<BytesRef> terms = new List();
        // enough terms to avoid the rewrite
        int numTerms = TestUtil.NextInt(Random(), AbstractMultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD + 1, 100);
        for (int i = 0; i < numTerms; ++i)
        {
            BytesRef term = NewBytesRef(RandomStrings.RandomUnicodeOfCodepointLength(Random(), 10));
            terms.Add(term);
        }

        AssertEquals(0, new IndexSearcher(wrapped).Count(new TermInSetQuery("bar", terms)));
        // missing field
        AssertEquals(0, counter.Get());
        new IndexSearcher(wrapped).Count(new TermInSetQuery("foo", terms));
        AssertEquals(1, counter.Get());
        wrapped.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryToString()
    {
        TermInSetQuery query = new TermInSetQuery("field", List.Of(NewBytesRef(new byte[] { (byte)(0xff), (byte)(0xfe) })));
        AssertEquals("field:([ff fe])", query.ToString());
    }

    public virtual void TestIsConsideredCostlyByQueryCache()
    {
        TermInSetQuery query = new TermInSetQuery("foo", List.Of(NewBytesRef("bar"), NewBytesRef("baz")));
        UsageTrackingQueryCachingPolicy policy = new UsageTrackingQueryCachingPolicy();
        AssertFalse(policy.ShouldCache(query));
        policy.OnUse(query);
        policy.OnUse(query);
        // cached after two uses
        AssertTrue(policy.ShouldCache(query));
    }

    public virtual void TestVisitor()
    {
        // singleton reports back to consumeTerms()
        TermInSetQuery singleton = new TermInSetQuery("field", List.Of(NewBytesRef("term1")));
        singleton.Visit(new AnonymousQueryVisitor());
        // multiple values built into automaton
        IList<BytesRef> terms = new List();
        for (int i = 0; i < 100; i++)
        {
            terms.Add(NewBytesRef("term" + i));
        }

        TermInSetQuery t = new TermInSetQuery("field", terms);
        t.Visit(new AnonymousQueryVisitor1());
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            AssertEquals(1, terms.Length);
            AssertEquals(new Term("field", NewBytesRef("term1")), terms[0]);
        }

        public override void ConsumeTermsMatching(Query query, string field, Func<ByteRunAutomaton> automaton)
        {
            Fail("Singleton TermInSetQuery should not try to build ByteRunAutomaton");
        }
    }

    private sealed class AnonymousQueryVisitor1 : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            Fail("TermInSetQuery with multiple terms should build automaton");
        }

        public override void ConsumeTermsMatching(Query query, string field, Func<ByteRunAutomaton> automaton)
        {
            ByteRunAutomaton a = automaton.Get();
            BytesRef test = NewBytesRef("nonmatching");
            AssertFalse(a.Run(test.bytes, test.offset, test.length));
            foreach (BytesRef term in terms)
            {
                AssertTrue(a.Run(term.bytes, term.offset, term.length));
            }
        }
    }

    public virtual void TestTermsIterator()
    {
        TermInSetQuery empty = new TermInSetQuery("field", Collections.EmptyList());
        BytesRefIterator it = empty.GetBytesRefIterator();
        AssertNull(it.Next());
        TermInSetQuery query = new TermInSetQuery("field", List.Of(NewBytesRef("term1"), NewBytesRef("term2"), NewBytesRef("term3")));
        it = query.GetBytesRefIterator();
        AssertEquals(NewBytesRef("term1"), it.Next());
        AssertEquals(NewBytesRef("term2"), it.Next());
        AssertEquals(NewBytesRef("term3"), it.Next());
        AssertNull(it.Next());
    }
}