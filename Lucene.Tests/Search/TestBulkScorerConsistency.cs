using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Search;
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
/// <summary>
/// Differential oracle: the optimised bulk-scoring path must produce the same document set as the
/// doc-by-doc {@link Scorer} path ({@link ScorerIndexSearcher}) for random queries over random
/// indexes. Compares match sets only, not scores. Written after the {@code
/// DocValuesRangeIterator.docIDRunEnd()} bug (GH#16450), which this harness catches.
/// </summary>
public class TestBulkScorerConsistency : LuceneTestCase
{
    /// <summary>
    /// Random index, random queries, fast == slow. The fast side is a bare {@link IndexSearcher} so
    /// the production bulk scorers run unwrapped by the test framework.
    /// </summary>
    public virtual void TestBulkEqualsScorer()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            IList<FieldSpec> fields = new RandomIndexBuilder(Random()).Build(dir);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher fastSearcher = new IndexSearcher(reader);
                ScorerIndexSearcher slowSearcher = new ScorerIndexSearcher(reader);
                fastSearcher.SetQueryCache(null);
                slowSearcher.SetQueryCache(null);

                RandomLuceneQueryGenerator gen = new RandomLuceneQueryGenerator(Random(), fields);
                int numQueries = TestUtil.NextInt(Random(), 20, 100);
                for (int q = 0; q < numQueries; q++)
                {
                    AssertBulkEqualsScorer(fastSearcher, slowSearcher, gen.Next());
                }
            }
        }
    }

    /// <summary>
    /// Self-test: a bulk scorer that collects without checking matches must be flagged.
    /// </summary>
    public virtual void TestHarnessDetectsBrokenBulkScorer()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
            {
                for (int i = 0; i < 100; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("f", i % 2 == 0 ? "even" : "odd", Field.Store.NO));
                    w.AddDocument(doc);
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                ScorerIndexSearcher correct = new ScorerIndexSearcher(reader);
                LyingIndexSearcher lying = new LyingIndexSearcher(reader);
                correct.SetQueryCache(null);
                lying.SetQueryCache(null);

                int maxDoc = reader.MaxDoc();
                Query query = new TermQuery(new Term("f", "even"));

                FixedBitSet correctResult = correct.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
                FixedBitSet lyingResult = lying.Search(query, FixedBitSetCollector.CreateManager(maxDoc));

                AssertEquals(50, correctResult.Cardinality());
                AssertFalse(lyingResult.Equals(correctResult));
                AssertEquals(maxDoc, lyingResult.Cardinality());
            }
        }
    }

    /// <summary>
    /// Regression test for GH#16450: {@code docIDRunEnd()} over-reported for a non-contiguous ordinal
    /// set, so on a {@code WINDOW_SIZE + 1}-doc index the trailing single-doc window looked fully
    /// matching and {@code DenseConjunctionBulkScorer} collected it via {@code collectRange} without
    /// confirming {@code matches()}.
    /// </summary>
    public virtual void TestDVOrdinalSetFalsePositive()
    {
        int maxDoc = DenseConjunctionBulkScorer.WINDOW_SIZE + 1;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
            {
                for (int i = 0; i < maxDoc; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // Most docs: "aaa" (ord 0). Every 100th: "ccc" (ord 2) to establish the 3-term vocab.
                    // Last doc: "bbb" (ord 1) — inside bounding range [0,2] but NOT in set {0,2}.
                    string val = (i == maxDoc - 1) ? "bbb" : (i % 100 == 0 ? "ccc" : "aaa");
                    doc.Add(SortedDocValuesField.IndexedField("dv", new BytesRef(val)));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher fast = new IndexSearcher(reader);
                ScorerIndexSearcher slow = new ScorerIndexSearcher(reader);
                fast.SetQueryCache(null);
                slow.SetQueryCache(null);

                // Ordinal set {aaa=0, ccc=2} with gap at bbb=1: non-contiguous, so the block iterator
                // cannot prove whole-block matches and docIDRunEnd() must stay conservative.
                Query setQuery = SortedDocValuesField.NewSlowSetQuery("dv", ListUtils.Of(new BytesRef("aaa"), new BytesRef("ccc")));
                Query rangeQuery = SortedDocValuesField.NewSlowRangeQuery("dv", new BytesRef("aaa"), new BytesRef("ccc"), true, true);
                Query q = new BooleanQuery.Builder().Add(setQuery, BooleanClause.Occur.FILTER).Add(rangeQuery, BooleanClause.Occur.FILTER).Build();

                FixedBitSet fastBits = fast.Search(q, FixedBitSetCollector.CreateManager(maxDoc));
                FixedBitSet slowBits = slow.Search(q, FixedBitSetCollector.CreateManager(maxDoc));
                AssertEquals("fast path cardinality", maxDoc - 1, fastBits.Cardinality());
                AssertEquals("slow path cardinality", maxDoc - 1, slowBits.Cardinality());
            }
        }
    }

    internal static void AssertBulkEqualsScorer(IndexSearcher fastSearcher, ScorerIndexSearcher slowSearcher, Query query)
    {
        int maxDoc = fastSearcher.GetIndexReader().MaxDoc();
        FixedBitSet fast = fastSearcher.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
        FixedBitSet slow = slowSearcher.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
        if (slow.Equals(fast) == false)
        {
            StringBuilder diff = new StringBuilder();
            for (int doc = 0, shown = 0; doc < maxDoc && shown < 10; doc++)
            {
                if (slow.Get(doc) != fast.Get(doc))
                {
                    diff.Append(doc).Append(slow.Get(doc) ? " missed by bulk; " : " bulk false positive; ");
                    shown++;
                }
            }

            Fail("bulk scorer and doc-by-doc scorer disagree on: " + query + " — docs: " + diff);
        }
    }

    // Replaces the real bulk scorer with one that collects every doc in [min, max)
    // unconditionally (i.e. claims all docs match). Used only by testHarnessDetectsBrokenBulkScorer
    // to confirm the oracle catches a scorer that over-reports.
    internal class LyingIndexSearcher : IndexSearcher
    {
        internal LyingIndexSearcher(Lucene.Index.IndexReader r) : base(r)
        {
        }

        protected override void SearchLeaf(LeafReaderContext ctx, int minDocId, int maxDocId, Weight weight, Collector collector)
        {
            LeafCollector leafCollector;
            try
            {
                leafCollector = collector.GetLeafCollector(ctx);
            }
            catch (CollectionTerminatedException _)
            {
                return;
            }

            ScorerSupplier ss = weight.ScorerSupplier(ctx);
            if (ss == null)
            {
                leafCollector.Finish();
                return;
            }

            BulkScorer real = ss.BulkScorer();
            if (real == null)
            {
                leafCollector.Finish();
                return;
            }

            try
            {
                int maxDoc = Math.Min(maxDocId, ctx.Reader().MaxDoc());
                new LyingBulkScorer(real).Score(leafCollector, ctx.Reader().GetLiveDocs(), minDocId, maxDoc);
            }
            catch (CollectionTerminatedException _)
            {
                // normal
            }

            leafCollector.Finish();
        }
    }

    internal class LyingBulkScorer : BulkScorer
    {
        private readonly BulkScorer @in;

        internal LyingBulkScorer(BulkScorer @in)
        {
            this.@in = @in;
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            collector.SetScorer(new AnonymousScorable());
            for (int doc = min; doc < max; doc++)
            {
                if (acceptDocs == null || acceptDocs.Get(doc))
                {
                    collector.Collect(doc);
                }
            }

            return max;
        }

        private sealed class AnonymousScorable() : Scorable
        {
            public override float Score()
            {
                return 0F;
            }
        }

        public override long Cost()
        {
            return @in.Cost();
        }
    }
}
