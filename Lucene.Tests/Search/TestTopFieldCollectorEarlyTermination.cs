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
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(SortField.FIELD_DOC)));
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), null));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), null));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("b", SortField.Type.LONG))));
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(new SortField("b", SortField.Type.LONG))));
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(SortField.FIELD_DOC), new Sort(new SortField("b", SortField.Type.LONG), SortField.FIELD_DOC)));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(SortField.FIELD_DOC)));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), SortField.FIELD_DOC), new Sort(SortField.FIELD_DOC)));
    }

    public virtual void TestCanEarlyTerminateOnPrefix()
    {
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("a", SortField.Type.LONG))));
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));
        AssertTrue(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG, true)), null));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG, true)), new Sort(new SortField("a", SortField.Type.LONG, false))));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG))));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("a", SortField.Type.LONG), new SortField("c", SortField.Type.STRING))));
        AssertFalse(TopFieldCollector.CanEarlyTerminate(new Sort(new SortField("a", SortField.Type.LONG), new SortField("b", SortField.Type.STRING)), new Sort(new SortField("c", SortField.Type.LONG), new SortField("b", SortField.Type.STRING))));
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
        // leaf is prefix-sorted, so the collector decides "search sort is part of index sort" = true
        // for it and calls disableSkipping().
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
}