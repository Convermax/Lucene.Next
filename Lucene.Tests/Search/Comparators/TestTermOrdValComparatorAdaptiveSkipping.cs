using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Search.Comparators;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestTermOrdValComparatorAdaptiveSkipping : LuceneTestCase
{
    private static readonly string SORT_FIELD_SKIP = "sort.skip";
    private static readonly string SORT_FIELD_NO_SKIP = "sort.noskip";
    private static readonly string QUERY_FIELD = "match";
    private static readonly string QUERY_VALUE = "yes";
    private static readonly int NUM_DOCS = 200000;
    private static readonly int NUM_HITS = 10;
    private static readonly int TOTAL_HITS_THRESHOLD = 1;
    /// <summary>
    /// For interleaved data (alternating values uncorrelated with doc order), the adaptive logic may
    /// disable skipping. Verify that top-N results are identical to the non-skip baseline.
    /// </summary>
    public virtual void TestResultsCorrectForInterleavedData()
    {
        BytesRef a = new BytesRef("a");
        BytesRef z = new BytesRef("z");
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildIndex(dir, ((i) => (i & 1) == 0 ? a : z));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                AssertTopNMatch(new IndexSearcher(reader));
            }
        }
    }

    /// <summary>
    /// For clustered data (values sorted with doc order), skipping should remain active and prune
    /// non-competitive blocks. Verify results are correct AND that totalHits is significantly lower
    /// with skipping, showing that the adaptive logic did not incorrectly disable.
    /// </summary>
    public virtual void TestSkippingEffectiveForClusteredData()
    {
        BytesRef a = new BytesRef("a");
        BytesRef z = new BytesRef("z");
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildIndex(dir, ((i) => i < NUM_DOCS / 2 ? a : z));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AssertTopNMatch(searcher);
                TopFieldDocs withSkip = SearchSort(searcher, SORT_FIELD_SKIP);
                TopFieldDocs withoutSkip = SearchSort(searcher, SORT_FIELD_NO_SKIP);
                AssertTrue("Expected skip-enabled totalHits (" + withSkip.totalHits.value + ") to be significantly lower than non-skip (" + withoutSkip.totalHits.value + "), proving skipping was not incorrectly disabled", withSkip.totalHits.value < withoutSkip.totalHits.value * 3 / 4);
            }
        }
    }

    /// <summary>
    /// For random data, results must still be correct regardless of whether skipping is active or
    /// adaptively disabled.
    /// </summary>
    public virtual void TestResultsCorrectForRandomData()
    {
        BytesRef[] values = new BytesRef[26];
        for (int i = 0; i < 26; i++)
        {
            values[i] = new BytesRef(((char)('a' + i)).ToString());
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildIndex(dir, ((_) => values[Random().NextInt(values.Length)]));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                AssertTopNMatch(new IndexSearcher(reader));
            }
        }
    }

    /// <summary>
    /// Directly exercises the comparator with interleaved data and verifies that adaptive disabling
    /// fires via {@link TermOrdValComparator.TermOrdValLeafComparator#isSkippingDisabled()}.
    /// </summary>
    public virtual void TestAdaptiveDisablingFiresForInterleavedData()
    {
        BytesRef a = new BytesRef("a");
        BytesRef z = new BytesRef("z");
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildIndex(dir, ((i) => (i & 1) == 0 ? a : z));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves().Count);
                LeafReaderContext leafContext = reader.Leaves()[0];
                int maxDoc = leafContext.Reader().MaxDoc();
                TermOrdValComparator comparator = new TermOrdValComparator(1, SORT_FIELD_SKIP, false, false, Pruning.GREATER_THAN);
                LeafFieldComparator leafComp = comparator.GetLeafComparator(leafContext);
                AssertTrue(leafComp is TermOrdValComparator.TermOrdValLeafComparator);
                var typedLeafComp = (TermOrdValComparator.TermOrdValLeafComparator)(leafComp);
                leafComp.Copy(0, 0);
                leafComp.SetBottom(0);
                leafComp.SetHitsThresholdReached();
                DocIdSetIterator competitiveIter = leafComp.CompetitiveIterator();
                AssumeTrue("Competitive iterator not available (codec may not support skip index)", competitiveIter != null);
                AssertFalse("Skipping should not be disabled before iteration", typedLeafComp.IsSkippingDisabled());
                // Advance through the entire segment
                int doc = 0;
                while (doc < maxDoc)
                {
                    int next = competitiveIter.Advance(doc);
                    if (next == DocIdSetIterator.NO_MORE_DOCS)
                        break;
                    doc = next + 1;
                }

                AssertTrue("Skipping should be adaptively disabled after traversing interleaved data", typedLeafComp.IsSkippingDisabled());
            }
        }
    }

    /// <summary>
    /// Directly exercises the comparator with clustered data and verifies that adaptive disabling does
    /// NOT fire, because the skip iterator successfully skips non-competitive blocks.
    /// </summary>
    public virtual void TestAdaptiveDisablingDoesNotFireForClusteredData()
    {
        BytesRef a = new BytesRef("a");
        BytesRef z = new BytesRef("z");
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildIndex(dir, ((i) => i < NUM_DOCS / 2 ? a : z));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves().Count);
                LeafReaderContext leafContext = reader.Leaves()[0];
                int maxDoc = leafContext.Reader().MaxDoc();
                TermOrdValComparator comparator = new TermOrdValComparator(1, SORT_FIELD_SKIP, false, false, Pruning.GREATER_THAN);
                LeafFieldComparator leafComp = comparator.GetLeafComparator(leafContext);
                AssertTrue(leafComp is TermOrdValComparator.TermOrdValLeafComparator);
                var typedLeafComp = (TermOrdValComparator.TermOrdValLeafComparator)(leafComp);
                leafComp.Copy(0, 0);
                leafComp.SetBottom(0);
                leafComp.SetHitsThresholdReached();
                DocIdSetIterator competitiveIter = leafComp.CompetitiveIterator();
                AssumeTrue("Competitive iterator not available (codec may not support skip index)", competitiveIter != null);
                // Advance through the entire segment
                int doc = 0;
                while (doc < maxDoc)
                {
                    int next = competitiveIter.Advance(doc);
                    if (next == DocIdSetIterator.NO_MORE_DOCS)
                        break;
                    doc = next + 1;
                }

                AssertFalse("Skipping should remain active for clustered data", typedLeafComp.IsSkippingDisabled());
            }
        }
    }

    private void BuildIndex(Lucene.Store.Directory dir, IntFunction<BytesRef> valueSupplier)
    {
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        // Use a LogMergePolicy to ensure segments are merged in order, preserving the document
        // layout. Random merge policies like MockRandomMergePolicy can reorder segments during
        // forceMerge, which would interleave clustered values and break test assertions.
        config.SetMergePolicy(NewLogMergePolicy());
        // A random tiny maxBufferedDocs creates tens of thousands of segments to merge
        config.SetMaxBufferedDocs(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH);
        config.SetRAMBufferSizeMB(256);
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config))
        {
            for (int i = 0; i < NUM_DOCS; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField(QUERY_FIELD, QUERY_VALUE, Field.Store.NO));
                BytesRef value = valueSupplier(i);
                doc.Add(new SortedDocValuesField(SORT_FIELD_NO_SKIP, value));
                doc.Add(SortedDocValuesField.IndexedField(SORT_FIELD_SKIP, value));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }
    }

    private void AssertTopNMatch(IndexSearcher searcher)
    {
        TopFieldDocs withSkip = SearchSort(searcher, SORT_FIELD_SKIP);
        TopFieldDocs withoutSkip = SearchSort(searcher, SORT_FIELD_NO_SKIP);
        AssertEquals("Top-N result count should match", withSkip.scoreDocs.Length, withoutSkip.scoreDocs.Length);
        for (int i = 0; i < withSkip.scoreDocs.Length; i++)
        {
            FieldDoc skipDoc = (FieldDoc)(withSkip.scoreDocs[i]);
            FieldDoc noSkipDoc = (FieldDoc)(withoutSkip.scoreDocs[i]);
            AssertEquals("Sort value at position " + i + " should match", skipDoc.fields.GetValue(0), noSkipDoc.fields.GetValue(0));
        }
    }

    private TopFieldDocs SearchSort(IndexSearcher searcher, string field)
    {
        Query query = new TermQuery(new Term(QUERY_FIELD, QUERY_VALUE));
        SortField sortField = new SortField(field, SortField.Type.STRING);
        Sort sort = new Sort(sortField, SortField.FIELD_SCORE);
        TopFieldCollectorManager manager = new TopFieldCollectorManager(sort, NUM_HITS, null, TOTAL_HITS_THRESHOLD);
        return searcher.Search(query, manager);
    }
}