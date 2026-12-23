using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.IndexSearcher;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Codecs.Lucene90;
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
public class TestTopFieldCollectorEarlyTermination : LuceneTestCase
{
    private int numDocs;
    private IList<string> terms;
    private Lucene.Store.Directory dir;
    private readonly Sort sort = new Sort(new SortField("ndv1", SortField.Type.LONG));
    private RandomIndexWriter iw;
    private IndexReader reader;
    private static readonly int FORCE_MERGE_MAX_SEGMENT_COUNT = 5;
    private Lucene.Document.Document RandomDocument()
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("ndv1", Random().NextInt(10)));
        doc.Add(new NumericDocValuesField("ndv2", Random().NextInt(10)));
        doc.Add(new StringField("s", RandomPicks.RandomFrom(Random(), terms), Field.Store.YES));
        return doc;
    }

    private void CreateRandomIndex(bool singleSortedSegment)
    {
        dir = NewDirectory();
        numDocs = AtLeast(150);
        int numTerms = TestUtil.NextInt(Random(), 1, numDocs / 5);
        HashSet<string> randomTerms = new HashSet<string>();
        while (randomTerms.Count < numTerms)
        {
            randomTerms.Add(TestUtil.RandomSimpleString(Random()));
        }

        terms = new List<string>(randomTerms);
        int seed = Random().NextInt();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(new Random(seed)));
        if (iwc.GetMergePolicy() is MockRandomMergePolicy)
        {
            // MockRandomMP randomly wraps the leaf readers which makes merging angry
            iwc.SetMergePolicy(NewTieredMergePolicy());
        }

        // for reproducible tests
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        iwc.SetIndexSort(sort);
        iw = new RandomIndexWriter(new Random(seed), dir, iwc);
        // don't do this, it may happen anyway with MockRandomMP
        iw.SetDoRandomForceMerge(false);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = RandomDocument();
            iw.AddDocument(doc);
            if (i == numDocs / 2 || (i != numDocs - 1 && Random().NextInt(8) == 0))
            {
                iw.Commit();
            }

            if (Random().NextInt(15) == 0)
            {
                string term = RandomPicks.RandomFrom(Random(), terms);
                iw.DeleteDocuments(new Term("s", term));
            }
        }

        if (singleSortedSegment)
        {
            iw.ForceMerge(1);
        }
        else if (Random().NextBoolean())
        {
            iw.ForceMerge(FORCE_MERGE_MAX_SEGMENT_COUNT);
        }

        reader = iw.GetReader();
        if (reader.NumDocs() == 0)
        {
            iw.AddDocument(new Lucene.Document.Document());
            reader.Dispose();
            reader = iw.GetReader();
        }
    }

    private void CloseIndex()
    {
        reader.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestEarlyTermination()
    {
        DoTestEarlyTermination(false);
    }

    public virtual void TestEarlyTerminationWhenPaging()
    {
        DoTestEarlyTermination(true);
    }

    private void DoTestEarlyTermination(bool paging)
    {
        int iters = AtLeast(1);
        for (int i = 0; i < iters; ++i)
        {
            CreateRandomIndex(false);
            for (int j = 0; j < iters; ++j)
            {
                IndexSearcher searcher = NewSearcher(reader);
                int maxSliceSize = 0;
                foreach (LeafSlice slice in searcher.GetSlices())
                {
                    // number of live docs in the slice
                    int numDocs = 0;
                    foreach (LeafReaderContextPartition partition in slice.partitions)
                    {
                        Bits liveDocs = partition.ctx.Reader().GetLiveDocs();
                        int maxDoc = Math.Min(partition.maxDocId, partition.ctx.Reader().MaxDoc());
                        for (int doc = partition.minDocId; doc < maxDoc; ++doc)
                        {
                            if (liveDocs == null || liveDocs[doc])
                            {
                                numDocs++;
                            }
                        }
                    }

                    maxSliceSize = Math.Max(maxSliceSize, numDocs);
                }

                int numHits = TestUtil.NextInt(Random(), 1, numDocs);
                FieldDoc after;
                if (paging)
                {
                    if (!(searcher.GetIndexReader().NumDocs() > 0))
                        throw new InvalidOperationException("searcher.GetIndexReader().NumDocs()>0");
                    TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, sort);
                    after = (FieldDoc)(td.scoreDocs[td.scoreDocs.Length - 1]);
                }
                else
                {
                    after = null;
                }

                TopFieldCollectorManager manager1 = new TopFieldCollectorManager(sort, numHits, after, int.MaxValue);
                TopFieldCollectorManager manager2 = new TopFieldCollectorManager(sort, numHits, after, 1);
                Query query;
                if (Random().NextBoolean())
                {
                    query = new TermQuery(new Term("s", RandomPicks.RandomFrom(Random(), terms)));
                }
                else
                {
                    query = MatchAllDocsQuery.INSTANCE;
                }

                TopDocs td1 = searcher.Search(query, manager1);
                TopDocs td2 = searcher.Search(query, manager2);
                AssertNotEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td1.totalHits.relation);
                if (paging == false && maxSliceSize > numHits && query is MatchAllDocsQuery)
                {
                    // Make sure that we sometimes early terminate
                    AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td2.totalHits.relation);
                }

                if (td2.totalHits.relation == TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO)
                {
                    AssertTrue(td2.totalHits.value >= td1.scoreDocs.Length);
                    AssertTrue(td2.totalHits.value <= reader.MaxDoc());
                }
                else
                {
                    AssertEquals(td2.totalHits.value, td1.totalHits.value);
                }

                CheckHits.CheckEqual(query, td1.scoreDocs, td2.scoreDocs);
            }

            CloseIndex();
        }
    }

    public virtual void TestCanEarlyTerminateOnDocId()
    {
        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(SortField.FIELD_DOC)));

        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), null));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), null));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("b", SortField.Type.LONG))));

        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(new SortField("b", SortField.Type.LONG))));

        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(new SortField("b", SortField.Type.LONG), SortField.FIELD_DOC)));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(SortField.FIELD_DOC)));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), SortField.FIELD_DOC), new Sort(SortField.FIELD_DOC)));
    }

    public virtual void TestCanEarlyTerminateOnPrefix()
    {
        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("a", SortField.Type.LONG))));

        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));

        AssertTrue(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG, true)), null));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG, true)), new Sort(new SortField("a", SortField.Type.LONG, false))));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG))));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("c", SortField.Type.STRING))));

        AssertFalse(FieldValueHitQueue<FieldValueHitQueue.Entry>.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("c", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));
    }

    /// <summary>
    /// GITHUB#14399: whether the search sort is a prefix of the index sort must be decided per
    /// segment. A single index has one index sort (IndexWriter enforces it), but a MultiReader can
    /// span indexes sorted differently: here the first index is sorted so the search sort IS a prefix
    /// (early termination is eligible) while the second is sorted the opposite way (it is NOT).
    /// Deciding once from the first leaf answers "yes" for both, which early-terminates the second
    /// leaf and drops the result that should rank first.
    /// </summary>
    public virtual void TestMultiReaderWithDifferentIndexSorts()
    {
        Sort ascSort = new Sort(new SortField("ndv", SortField.Type.LONG));

        // Index A: sorted ndv ASC, many docs with a moderate value (50). Under an ASC search sort this
        // leaf is prefix-sorted, so its leaf comparator is the early-terminating one.
        Lucene.Store.Directory dirA = NewDirectory();
        Lucene.Index.IndexWriterConfig iwcA = NewIndexWriterConfig().SetIndexSort(ascSort);
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dirA, iwcA))
        {
            for (int i = 0; i < 20; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("ndv", 50L));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        // Index B: sorted ndv DESC (a DIFFERENT index sort). Its most competitive doc for an ASC search
        // (value 1) is written LAST, so in docid order the leaf is [90, 90, ..., 1]. If leaf B is
        // wrongly treated as prefix-sorted, collection terminates in docid order after the threshold
        // and never reaches the trailing value 1 -- the true top result is dropped.
        Lucene.Store.Directory dirB = NewDirectory();
        Lucene.Index.IndexWriterConfig iwcB = NewIndexWriterConfig().SetIndexSort(new Sort(new SortField("ndv", SortField.Type.LONG, true)));
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dirB, iwcB))
        {
            for (int i = 0; i < 20; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("ndv", 90L));
                w.AddDocument(doc);
            }

            Lucene.Document.Document winner = new Lucene.Document.Document();
            winner.Add(new NumericDocValuesField("ndv", 1L)); // the smallest value overall
            w.AddDocument(winner);
            w.ForceMerge(1);
        }

        DirectoryReader readerA = DirectoryReader.Open(dirA);
        DirectoryReader readerB = DirectoryReader.Open(dirB);
        // MultiReader with A first, so the first leaf is the ASC-sorted one (search sort is a prefix ->
        // eligible for early termination); the B leaf is DESC-sorted (not a prefix).
        MultiReader multiReader = new MultiReader(readerA, readerB);
        try
        {
            // Force both leaves into a single slice so one collector sees both the ASC-sorted and the
            // DESC-sorted leaf.
            IndexSearcher searcher = new AnonymousIndexSearcher(multiReader);
            // numHits=1, threshold=1: want the single smallest value overall, which is 1 (last docid of
            // leaf B). Correct answer is 1; the bug drops it and returns 50 (from leaf A).
            TopFieldCollectorManager manager = new TopFieldCollectorManager(ascSort, 1, null, 1);
            TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, manager);

            AssertEquals(1, td.scoreDocs.Length);
            long topValue = (long)((FieldDoc)td.scoreDocs[0]).fields.GetValue(0);
            AssertEquals("the smallest value (1, trailing docid of leaf B) must win", 1L, topValue);
        }
        finally
        {
            multiReader.Dispose();
            readerA.Dispose();
            readerB.Dispose();
            IOUtils.Dispose(dirA, dirB);
        }
    }

    private sealed class AnonymousIndexSearcher(MultiReader multiReader) : IndexSearcher(multiReader)
    {
        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            IList<LeafReaderContextPartition> partitions = new List<LeafReaderContextPartition>();
            foreach (LeafReaderContext ctx in leaves)
            {
                partitions.Add(LeafReaderContextPartition.CreateForEntireSegment(ctx));
            }

            return new LeafSlice[] { new LeafSlice(partitions) };
        }
    }

    /// <summary>
    /// Builds a single segment index sorted by {@code indexSort}, with docs {@code (a(i), b(i))}.
    /// </summary>
    private Lucene.Store.Directory IndexAB(Sort indexSort, Func<long, long> a, int numDocs)
    {
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetIndexSort(indexSort);
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("a", a(i)));
                doc.Add(new NumericDocValuesField("b", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        return d;
    }

    private TopFieldDocs Search(Lucene.Store.Directory d, Sort sort, int numHits, FieldDoc after)
    {
        using (DirectoryReader r = DirectoryReader.Open(d))
        {
            IndexSearcher searcher = new IndexSearcher(r);
            return searcher.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(sort, numHits, after, 5));
        }
    }

    public virtual void TestEffectiveIndexSortSkipsConstantLeadingField()
    {
        Sort indexSort = new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.LONG));
        Sort searchSort = new Sort(new SortField("b", SortField.Type.LONG));
        int numDocs = 500;

        // "a" is constant, so docs are really ordered by "b" and we can stop early
        Lucene.Store.Directory constant = IndexAB(indexSort, _ => 7, numDocs);
        TopFieldDocs td = Search(constant, searchSort, 5, null);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td.totalHits.relation);
        AssertTrue(td.totalHits.value < numDocs);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals((long)i, (long)((FieldDoc)td.scoreDocs[i]).fields.GetValue(0));
        }

        // "a" varies, so "b" is not globally ordered and every doc has to be visited
        Lucene.Store.Directory varying = IndexAB(indexSort, i => i % 2, numDocs);
        td = Search(varying, searchSort, 5, null);
        AssertEquals(numDocs, td.totalHits.value);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals((long)i, (long)((FieldDoc)td.scoreDocs[i]).fields.GetValue(0));
        }

        IOUtils.Dispose(constant, varying);
    }

    public virtual void TestWithoutPruningStillEarlyTerminatesOnIndexSort()
    {
        Sort indexSort = new Sort(new SortField("b", SortField.Type.LONG));
        Sort searchSort = new Sort(SortField.WithoutPruning(new SortField("b", SortField.Type.LONG)));
        int numDocs = 500;
        Lucene.Store.Directory d = IndexAB(indexSort, i => i, numDocs);
        TopFieldDocs td = Search(d, searchSort, 5, null);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td.totalHits.relation);
        AssertTrue(td.totalHits.value < numDocs);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(i, td.scoreDocs[i].doc);
        }

        d.Dispose();
    }

    public virtual void TestNoIndexSortEarlyTerminationWithBlocks()
    {
        Sort indexSort = new Sort(new SortField("b", SortField.Type.LONG));
        int numBlocks = 200;
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetIndexSort(indexSort).SetParentField("parent");
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc))
        {
            for (int i = 0; i < numBlocks; i++)
            {
                Lucene.Document.Document child1 = new Lucene.Document.Document();
                Lucene.Document.Document child2 = new Lucene.Document.Document();
                Lucene.Document.Document parent = new Lucene.Document.Document();
                parent.Add(new NumericDocValuesField("b", i + 1));
                w.AddDocuments(ListUtils.Of(child1, child2, parent));
            }

            w.ForceMerge(1);
        }

        int numDocs = numBlocks * 3;

        // naively using the index-sort to enforce early termination would return the wrong
        // results here because the queue would fill with child documents and assume that
        // all subsequent documents would compare as worse, when in fact later parent documents
        // should displace the child docs.  Instead we disable sort-based early termination
        // when blocks are present in the leaf.
        TopFieldDocs td = Search(d, indexSort, 5, null);
        int[] expectedDocs = new int[] { 0, 1, 3, 4, 6 };
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], td.scoreDocs[i].doc);
        }

        // doc id order is unaffected by blocks
        td = Search(d, new Sort(SortField.FIELD_DOC), 5, null);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td.totalHits.relation);
        AssertTrue(td.totalHits.value < numDocs);
        d.Dispose();
    }

    public virtual void TestCompetitiveIteratorWithBlocks()
    {
        Sort indexSort = new Sort(new SortField("b", SortField.Type.LONG));
        int numBlocks = 200;
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetIndexSort(indexSort).SetParentField("parent").SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc))
        {
            for (int i = 0; i < numBlocks; i++)
            {
                Lucene.Document.Document child1 = new Lucene.Document.Document();
                Lucene.Document.Document child2 = new Lucene.Document.Document();
                Lucene.Document.Document parent = new Lucene.Document.Document();
                child1.Add(NumericDocValuesField.IndexedField("b", 1000 + i));
                child2.Add(NumericDocValuesField.IndexedField("b", 1000 + i));
                parent.Add(NumericDocValuesField.IndexedField("b", i));
                w.AddDocuments(ListUtils.Of(child1, child2, parent));
            }

            w.ForceMerge(1);
        }

        // the leading docs are children with large values, so index-sort early termination would
        // miss the parents; value-based pruning through the competitive iterator is still correct
        TopFieldDocs td = Search(d, indexSort, 5, null);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td.totalHits.relation);
        AssertTrue(td.totalHits.value < numBlocks * 3);
        int[] expectedDocs = new int[] { 2, 5, 8, 11, 14 };
        AssertEquals(expectedDocs.Length, td.scoreDocs.Length);
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], td.scoreDocs[i].doc);
            AssertEquals((long)i, ((FieldDoc)td.scoreDocs[i]).fields.GetValue(0));
        }

        d.Dispose();
    }

    public virtual void TestPagingOnIndexSort()
    {
        Sort sort = new Sort(new SortField("b", SortField.Type.LONG));
        int numDocs = 500;
        Lucene.Store.Directory d = IndexAB(sort, i => i, numDocs);
        FieldDoc after = null;
        int expected = 0;
        while (expected < numDocs)
        {
            TopFieldDocs td = Search(d, sort, 7, after);
            AssertTrue(td.scoreDocs.Length > 0);
            foreach (ScoreDoc sd in td.scoreDocs)
            {
                AssertEquals((long)expected++, (long)((FieldDoc)sd).fields.GetValue(0));
            }

            after = (FieldDoc)td.scoreDocs[td.scoreDocs.Length - 1];
        }

        AssertEquals(numDocs, expected);
        d.Dispose();
    }

    public virtual void TestEarlyTerminationInEverySegment()
    {
        Sort sort = new Sort(new SortField("b", SortField.Type.LONG));
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetIndexSort(sort);
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        int numSegments = 4;
        int docsPerSegment = 500;
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc))
        {
            for (int seg = 0; seg < numSegments; seg++)
            {
                for (int i = 0; i < docsPerSegment; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("b", i));
                    w.AddDocument(doc);
                }

                w.Commit();
            }
        }

        using (DirectoryReader r = DirectoryReader.Open(d))
        {
            int leaves = r.Leaves().Count;
            AssertTrue(leaves >= numSegments);
            IndexSearcher searcher = new IndexSearcher(r);
            TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(sort, 5, null, 5));
            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, td.totalHits.relation);
            // each segment stops shortly after the threshold, rather than only the first one
            AssertTrue(td.totalHits.value < leaves * 20);
            // every segment holds one 0 and one 1 first, so the best 5 are all among those
            for (int i = 0; i < 5; i++)
            {
                AssertTrue((long)((FieldDoc)td.scoreDocs[i]).fields.GetValue(0) <= 1);
            }
        }

        d.Dispose();
    }

    /// <summary>
    /// Docs are only in sort order within a segment, so the hits threshold being reached says nothing
    /// about whether the current doc beats the bottom of the queue when the queue was filled from an
    /// earlier segment. Here the queue is filled by segment A, the threshold is crossed on the first
    /// doc of segment B, and every doc in B is better than everything in A.
    /// </summary>
    public virtual void TestQueueFilledInEarlierSegment()
    {
        Sort sort = new Sort(new SortField("b", SortField.Type.LONG));
        int numHits = 5;
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetIndexSort(sort);
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, iwc))
        {
            // segment A: exactly numHits docs, all worse than those in B
            for (int i = 0; i < numHits; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("b", 1000 + i));
                w.AddDocument(doc);
            }

            w.Commit();
            // segment B: the threshold (numHits) is crossed on its first doc
            for (int i = 0; i < 50; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("b", i));
                w.AddDocument(doc);
            }

            w.Commit();
        }

        using (DirectoryReader r = DirectoryReader.Open(d))
        {
            AssertEquals(2, r.Leaves().Count);
            IndexSearcher searcher = new IndexSearcher(r);
            TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(sort, numHits, null, numHits));
            AssertEquals(numHits, td.scoreDocs.Length);
            for (int i = 0; i < numHits; i++)
            {
                AssertEquals((long)i, (long)((FieldDoc)td.scoreDocs[i]).fields.GetValue(0));
            }
        }

        d.Dispose();
    }
}