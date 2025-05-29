using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestTopDocsMerge : LuceneTestCase
{
    private class ShardSearcher : IndexSearcher
    {
        private readonly LeafReaderContext ctx;
        public ShardSearcher(LeafReaderContext ctx, IndexReaderContext parent) : base(parent)
        {
            this.ctx = ctx;
        }

        public virtual void Search(Weight weight, Collector collector)
        {
            SearchLeaf(ctx, 0, DocIdSetIterator.NO_MORE_DOCS, weight, collector);
        }

        public virtual TopDocs Search(Weight weight, int topN)
        {
            TopScoreDocCollector collector = new TopScoreDocCollectorManager(topN, null, int.MaxValue, false).NewCollector();
            SearchLeaf(ctx, 0, DocIdSetIterator.NO_MORE_DOCS, weight, collector);
            return collector.TopDocs();
        }

        public override string ToString()
        {
            return "ShardSearcher(" + ctx + ")";
        }
    }

    public virtual void TestSort_1()
    {
        TestSort(false);
    }

    public virtual void TestSort_2()
    {
        TestSort(true);
    }

    public virtual void TestInconsistentTopDocsFail()
    {
        TopDocs[] topDocs = new TopDocs[]
        {
            new TopDocs(new TotalHits(1, TotalHits.Relation.EQUAL_TO), new ScoreDoc[] { new ScoreDoc(1, 1.0F, 5) }),
            new TopDocs(new TotalHits(1, TotalHits.Relation.EQUAL_TO), new ScoreDoc[] { new ScoreDoc(1, 1.0F, -1) })
        };
        if (Random().NextBoolean())
        {
            ArrayUtil.Swap(topDocs, 0, 1);
        }

        ExpectThrows(typeof(ArgumentException), (() =>
        {
            TopDocs.Merge(0, 2, topDocs);
        }));
    }

    public virtual void TestPreAssignedShardIndex()
    {
        bool useConstantScore = Random().NextBoolean();
        int numTopDocs = 2 + Random().NextInt(10);
        List<TopDocs> topDocs = new List(numTopDocs);
        Dictionary<int, TopDocs> shardResultMapping = new Dictionary();
        int numHitsTotal = 0;
        for (int i = 0; i < numTopDocs; i++)
        {
            int numHits = 1 + Random().NextInt(10);
            numHitsTotal += numHits;
            ScoreDoc[] scoreDocs = new ScoreDoc[numHits];
            for (int j = 0; j < scoreDocs.Length; j++)
            {
                float score = useConstantScore ? 1.0F : Random().NextFloat();
                // we set the shard index to index in the list here but shuffle the entire list below
                scoreDocs[j] = new ScoreDoc((100 * i) + j, score, i);
            }

            topDocs.Add(new TopDocs(new TotalHits(numHits, TotalHits.Relation.EQUAL_TO), scoreDocs));
            shardResultMapping.Put(i, topDocs[i]);
        }

        // shuffle the entire thing such that we don't get 1 to 1 mapping of shard index to index in the
        // array
        // -- well likely ;)
        Collections.Shuffle(topDocs, Random());
        int from = Random().NextInt(numHitsTotal - 1);
        int size = 1 + Random().NextInt(numHitsTotal - from);
        // passing false here means TopDocs.merge uses the incoming ScoreDoc.shardIndex
        // that we already set, instead of the position of that TopDocs in the array:
        TopDocs merge = TopDocs.Merge(from, size, topDocs.ToArray(new TopDocs[0]));
        AssertTrue(merge.scoreDocs.Length > 0);
        foreach (ScoreDoc scoreDoc in merge.scoreDocs)
        {
            AssertTrue(scoreDoc.shardIndex != -1);
            TopDocs shardTopDocs = shardResultMapping[scoreDoc.shardIndex];
            AssertNotNull(shardTopDocs);
            bool found = false;
            foreach (ScoreDoc shardScoreDoc in shardTopDocs.scoreDocs)
            {
                if (shardScoreDoc == scoreDoc)
                {
                    found = true;
                    break;
                }
            }

            AssertTrue(found);
        }

        // now ensure merge is stable even if we use our own shard IDs
        Collections.Shuffle(topDocs, Random());
        TopDocs merge2 = TopDocs.Merge(from, size, topDocs.ToArray(new TopDocs[0]));
        AssertArrayEquals(merge.scoreDocs, merge2.scoreDocs);
    }

    internal virtual void TestSort(bool useFrom)
    {
        IndexReader reader = null;
        Org.Apache.Lucene.Store.Directory dir = null;
        int numDocs = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(100);
        string[] tokens = new string[]
        {
            "a",
            "b",
            "c",
            "d",
            "e"
        };
        if (VERBOSE)
        {
            System.@out.Println("TEST: make index");
        }

        {
            dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            string[] content = new string[AtLeast(20)];
            for (int contentIDX = 0; contentIDX < content.Length; contentIDX++)
            {
                StringBuilder sb = new StringBuilder();
                int numTokens = TestUtil.NextInt(Random(), 1, 10);
                for (int tokenIDX = 0; tokenIDX < numTokens; tokenIDX++)
                {
                    sb.Append(tokens[Random().NextInt(tokens.Length)]).Append(' ');
                }

                content[contentIDX] = sb.ToString();
            }

            for (int docIDX = 0; docIDX < numDocs; docIDX++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new SortedDocValuesField("string", new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()))));
                doc.Add(NewTextField("text", content[Random().NextInt(content.Length)], Field.Store.NO));
                doc.Add(new FloatDocValuesField("float", Random().NextFloat()));
                int intValue;
                if (Random().NextInt(100) == 17)
                {
                    intValue = int.MinValue;
                }
                else if (Random().NextInt(100) == 17)
                {
                    intValue = int.MaxValue;
                }
                else
                {
                    intValue = Random().NextInt();
                }

                doc.Add(new NumericDocValuesField("int", intValue));
                if (VERBOSE)
                {
                    System.@out.Println("  doc=" + doc);
                }

                w.AddDocument(doc);
            }

            reader = w.GetReader();
            w.Dispose();
        }

        // NOTE: sometimes reader has just one segment, which is
        // important to test
        IndexSearcher searcher = NewSearcher(reader);
        IndexReaderContext ctx = searcher.GetTopReaderContext();
        ShardSearcher[] subSearchers;
        int[] docStarts;
        if (ctx is LeafReaderContext)
        {
            subSearchers = new ShardSearcher[1];
            docStarts = new int[1];
            subSearchers[0] = new ShardSearcher((LeafReaderContext)(ctx), ctx);
            docStarts[0] = 0;
        }
        else
        {
            CompositeReaderContext compCTX = (CompositeReaderContext)(ctx);
            int size = compCTX.Leaves().Count;
            subSearchers = new ShardSearcher[size];
            docStarts = new int[size];
            int docBase = 0;
            for (int searcherIDX = 0; searcherIDX < subSearchers.Length; searcherIDX++)
            {
                LeafReaderContext leave = compCTX.Leaves()[searcherIDX];
                subSearchers[searcherIDX] = new ShardSearcher(leave, compCTX);
                docStarts[searcherIDX] = docBase;
                docBase += leave.Reader().MaxDoc();
            }
        }

        IList<SortField> sortFields = new List();
        sortFields.Add(new SortField("string", SortField.Type.STRING, true));
        sortFields.Add(new SortField("string", SortField.Type.STRING, false));
        sortFields.Add(new SortField("int", SortField.Type.INT, true));
        sortFields.Add(new SortField("int", SortField.Type.INT, false));
        sortFields.Add(new SortField("float", SortField.Type.FLOAT, true));
        sortFields.Add(new SortField("float", SortField.Type.FLOAT, false));
        sortFields.Add(new SortField(null, SortField.Type.SCORE, true));
        sortFields.Add(new SortField(null, SortField.Type.SCORE, false));
        sortFields.Add(new SortField(null, SortField.Type.DOC, true));
        sortFields.Add(new SortField(null, SortField.Type.DOC, false));
        int numIters = AtLeast(300);
        for (int iter = 0; iter < numIters; iter++)
        {
            // TODO: custom FieldComp...
            Query query = new TermQuery(new Term("text", tokens[Random().NextInt(tokens.Length)]));
            Sort sort;
            if (Random().NextInt(10) == 4)
            {
                // Sort by score
                sort = null;
            }
            else
            {
                SortField[] randomSortFields = new SortField[TestUtil.NextInt(Random(), 1, 3)];
                for (int sortIDX = 0; sortIDX < randomSortFields.Length; sortIDX++)
                {
                    randomSortFields[sortIDX] = sortFields[Random().NextInt(sortFields.Count)];
                }

                sort = new Sort(randomSortFields);
            }

            int numHits = TestUtil.NextInt(Random(), 1, numDocs + 5);
            if (VERBOSE)
            {
                System.@out.Println("TEST: search query=" + query + " sort=" + sort + " numHits=" + numHits);
            }

            int from = -1;
            int size = -1;
            // First search on whole index:
            TopDocs topHits;
            if (sort == null)
            {
                if (useFrom)
                {
                    from = TestUtil.NextInt(Random(), 0, numHits - 1);
                    size = numHits - from;
                    TopDocs tempTopHits = searcher.Search(query, new TopScoreDocCollectorManager(numHits, int.MaxValue));
                    if (from < tempTopHits.scoreDocs.Length)
                    {
                        // Can't use TopDocs#topDocs(start, howMany), since it has different behaviour when
                        // start >= hitCount
                        // than TopDocs#merge currently has
                        ScoreDoc[] newScoreDocs = new ScoreDoc[Math.Min(size, tempTopHits.scoreDocs.Length - from)];
                        Array.Copy(tempTopHits.scoreDocs, from, newScoreDocs, 0, newScoreDocs.Length);
                        tempTopHits.scoreDocs = newScoreDocs;
                        topHits = tempTopHits;
                    }
                    else
                    {
                        topHits = new TopDocs(tempTopHits.totalHits, new ScoreDoc[0]);
                    }
                }
                else
                {
                    topHits = searcher.Search(query, numHits);
                }
            }
            else
            {
                TopFieldDocs topFieldDocs = searcher.Search(query, new TopFieldCollectorManager(sort, numHits, int.MaxValue));
                if (useFrom)
                {
                    from = TestUtil.NextInt(Random(), 0, numHits - 1);
                    size = numHits - from;
                    if (from < topFieldDocs.scoreDocs.Length)
                    {
                        // Can't use TopDocs#topDocs(start, howMany), since it has different behaviour when
                        // start >= hitCount
                        // than TopDocs#merge currently has
                        ScoreDoc[] newScoreDocs = new ScoreDoc[Math.Min(size, topFieldDocs.scoreDocs.Length - from)];
                        Array.Copy(topFieldDocs.scoreDocs, from, newScoreDocs, 0, newScoreDocs.Length);
                        topFieldDocs.scoreDocs = newScoreDocs;
                        topHits = topFieldDocs;
                    }
                    else
                    {
                        topHits = new TopDocs(topFieldDocs.totalHits, new ScoreDoc[0]);
                    }
                }
                else
                {
                    topHits = topFieldDocs;
                }
            }

            if (VERBOSE)
            {
                if (useFrom)
                {
                    System.@out.Println("from=" + from + " size=" + size);
                }

                System.@out.Println("  top search: " + topHits.totalHits.Value() + " totalHits; hits=" + (topHits.scoreDocs == null ? "null" : topHits.scoreDocs.Length));
                if (topHits.scoreDocs != null)
                {
                    for (int hitIDX = 0; hitIDX < topHits.scoreDocs.Length; hitIDX++)
                    {
                        ScoreDoc sd = topHits.scoreDocs[hitIDX];
                        System.@out.Println("    doc=" + sd.doc + " score=" + sd.score);
                    }
                }
            }

            // ... then all shards:
            Weight w = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
            TopDocs[] shardHits;
            if (sort == null)
            {
                shardHits = new TopDocs[subSearchers.Length];
            }
            else
            {
                shardHits = new TopFieldDocs[subSearchers.Length];
            }

            for (int shardIDX = 0; shardIDX < subSearchers.Length; shardIDX++)
            {
                TopDocs subHits;
                ShardSearcher subSearcher = subSearchers[shardIDX];
                if (sort == null)
                {
                    subHits = subSearcher.Search(w, numHits);
                }
                else
                {
                    TopFieldCollector c = new TopFieldCollectorManager(sort, numHits, null, int.MaxValue, false).NewCollector();
                    subSearcher.Search(w, c);
                    subHits = c.TopDocs(0, numHits);
                }

                for (int i = 0; i < subHits.scoreDocs.Length; i++)
                {
                    subHits.scoreDocs[i].shardIndex = shardIDX;
                }

                shardHits[shardIDX] = subHits;
                if (VERBOSE)
                {
                    System.@out.Println("  shard=" + shardIDX + " " + subHits.totalHits.Value() + " totalHits hits=" + (subHits.scoreDocs == null ? "null" : subHits.scoreDocs.Length));
                    if (subHits.scoreDocs != null)
                    {
                        foreach (ScoreDoc sd in subHits.scoreDocs)
                        {
                            System.@out.Println("    doc=" + sd.doc + " score=" + sd.score);
                        }
                    }
                }
            }

            // Merge:
            TopDocs mergedHits;
            if (useFrom)
            {
                if (sort == null)
                {
                    mergedHits = TopDocs.Merge(from, size, shardHits);
                }
                else
                {
                    mergedHits = TopDocs.Merge(sort, from, size, (TopFieldDocs[])(shardHits));
                }
            }
            else
            {
                if (sort == null)
                {
                    mergedHits = TopDocs.Merge(numHits, shardHits);
                }
                else
                {
                    mergedHits = TopDocs.Merge(sort, numHits, (TopFieldDocs[])(shardHits));
                }
            }

            if (mergedHits.scoreDocs != null)
            {
                // Make sure the returned shards are correct:
                for (int hitIDX = 0; hitIDX < mergedHits.scoreDocs.Length; hitIDX++)
                {
                    ScoreDoc sd = mergedHits.scoreDocs[hitIDX];
                    AssertEquals("doc=" + sd.doc + " wrong shard", ReaderUtil.SubIndex(sd.doc, docStarts), sd.shardIndex);
                }
            }

            TestUtil.AssertConsistent(topHits, mergedHits);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeTotalHitsRelation()
    {
        TopDocs topDocs1 = new TopDocs(new TotalHits(2, TotalHits.Relation.EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 2F, 0) });
        TopDocs topDocs2 = new TopDocs(new TotalHits(1, TotalHits.Relation.EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 2F, 1) });
        TopDocs topDocs3 = new TopDocs(new TotalHits(1, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 2F, 2) });
        TopDocs topDocs4 = new TopDocs(new TotalHits(3, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 2F, 3) });
        TopDocs merged1 = TopDocs.Merge(1, new TopDocs[] { topDocs1, topDocs2 });
        AssertEquals(new TotalHits(3, TotalHits.Relation.EQUAL_TO), merged1.totalHits);
        TopDocs merged2 = TopDocs.Merge(1, new TopDocs[] { topDocs1, topDocs3 });
        AssertEquals(new TotalHits(3, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), merged2.totalHits);
        TopDocs merged3 = TopDocs.Merge(1, new TopDocs[] { topDocs3, topDocs4 });
        AssertEquals(new TotalHits(4, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), merged3.totalHits);
        TopDocs merged4 = TopDocs.Merge(1, new TopDocs[] { topDocs4, topDocs2 });
        AssertEquals(new TotalHits(4, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), merged4.totalHits);
    }
}