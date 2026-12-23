using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestReaderUtil : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
        {
            writer.AddDocument(new Lucene.Document.Document());
            writer.AddDocument(new Lucene.Document.Document());
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                ReaderUtil.PartitionedHits partitioned = ReaderUtil.PartitionByLeaf(new int[0], leaves);
                AssertEquals(leaves.Count, partitioned.docIdsByLeaf.Length);
                AssertEquals(leaves.Count, partitioned.ordinalsByLeaf.Length);
                for (int i = 0; i < leaves.Count; i++)
                {
                    AssertEquals(0, partitioned.docIdsByLeaf[i].Length);
                    AssertEquals(0, partitioned.ordinalsByLeaf[i].Length);
                }
            }
        }
    }

    /// <summary>
    /// Worked two-segment example with deliberately unsorted input: verifies per-leaf doc IDs are
    /// sorted, ordinals point back into the original input array, and the round-trip invariant holds.
    /// </summary>
    public virtual void TestTracksOriginalPositions()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(new Lucene.Document.Document());
            }

            writer.Commit();
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(new Lucene.Document.Document());
            }

            writer.Commit();

            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                AssertEquals(2, leaves.Count);

                // Input order is intentionally not docId-sorted; we want to verify ordinals point back
                // into this array (and that the per-leaf doc IDs come out sorted).
                int[] docIds = new int[] { 18, 2, 10, 9 };
                ReaderUtil.PartitionedHits partitioned = ReaderUtil.PartitionByLeaf(docIds, leaves);

                // Leaf 0 holds docs 0-9: {2 (ord 1), 9 (ord 3)}
                AssertArrayEquals(new int[] { 2, 9 }, partitioned.docIdsByLeaf[0]);
                AssertArrayEquals(new int[] { 1, 3 }, partitioned.ordinalsByLeaf[0]);

                // Leaf 1 holds docs 10-19: {10 (ord 2), 18 (ord 0)}
                AssertArrayEquals(new int[] { 10, 18 }, partitioned.docIdsByLeaf[1]);
                AssertArrayEquals(new int[] { 2, 0 }, partitioned.ordinalsByLeaf[1]);

                // Round-trip: docIdsByLeaf[k][i] == globalDocIds[ordinalsByLeaf[k][i]]
                for (int k = 0; k < leaves.Count; k++)
                {
                    int[] leafDocs = partitioned.docIdsByLeaf[k];
                    int[] leafOrds = partitioned.ordinalsByLeaf[k];
                    AssertEquals(leafDocs.Length, leafOrds.Length);
                    for (int i = 0; i < leafDocs.Length; i++)
                    {
                        AssertEquals(docIds[leafOrds[i]], leafDocs[i]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Leaves with no hits (including an empty middle leaf and trailing empty leaves) come back empty.
    /// </summary>

    public virtual void TestSkipsSegmentsWithNoHits()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            // Create 4 segments (docs 0-9, 10-19, 20-29, 30-39).
            for (int seg = 0; seg < 4; seg++)
            {
                for (int i = 0; i < 10; i++)
                {
                    writer.AddDocument(new Lucene.Document.Document());
                }

                writer.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                AssertEquals(4, leaves.Count);

                // Hits only in the first and third segments: empty middle leaf (1) and trailing empty
                // leaf (3). Input unsorted to also exercise sorting/ordinals.
                int[] docIds = new int[] { 25, 3 };
                ReaderUtil.PartitionedHits partitioned = ReaderUtil.PartitionByLeaf(docIds, leaves);

                AssertEquals(4, partitioned.docIdsByLeaf.Length);
                AssertEquals(4, partitioned.ordinalsByLeaf.Length);

                AssertArrayEquals(new int[] { 3 }, partitioned.docIdsByLeaf[0]);
                AssertArrayEquals(new int[] { 1 }, partitioned.ordinalsByLeaf[0]); // 3 was input index 1
                AssertEquals(0, partitioned.docIdsByLeaf[1].Length); // empty middle leaf
                AssertEquals(0, partitioned.ordinalsByLeaf[1].Length);
                AssertArrayEquals(new int[] { 25 }, partitioned.docIdsByLeaf[2]);
                AssertArrayEquals(new int[] { 0 }, partitioned.ordinalsByLeaf[2]); // 25 was input index 0
                AssertEquals(0, partitioned.docIdsByLeaf[3].Length); // trailing empty leaf
                AssertEquals(0, partitioned.ordinalsByLeaf[3].Length);
            }
        }
    }

    public virtual void TestDoesNotMutateInput()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
        {
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(new Lucene.Document.Document());
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                int[] docIds = new int[] { 9, 3, 0, 5 };
                int[] copy = (int[])docIds.Clone();
                ReaderUtil.PartitionByLeaf(docIds, leaves);
                AssertArrayEquals(copy, docIds);
            }
        }
    }


    public virtual void TestRandomized()
    {
        for (int iter = 0; iter < 100; iter++)
        {
            int numSegments = Random().NextInt(10) + 1;
            int totalDocs = 0;
            int[] docsPerSegment = new int[numSegments];
            for (int i = 0; i < numSegments; i++)
            {
                docsPerSegment[i] = Random().NextInt(100) + 1;
                totalDocs += docsPerSegment[i];
            }

            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                for (int seg = 0; seg < numSegments; seg++)
                {
                    for (int i = 0; i < docsPerSegment[seg]; i++)
                    {
                        writer.AddDocument(new Lucene.Document.Document());
                    }

                    writer.Commit();
                }

                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    IList<LeafReaderContext> leaves = reader.Leaves();
                    AssertEquals(numSegments, leaves.Count);
                    // Random hits (0 to totalDocs inclusive - covers empty and all-match).
                    int numHits = Random().NextInt(totalDocs + 1);
                    HashSet<int> hitSet = new HashSet<int>();
                    while (hitSet.Count < numHits)
                    {
                        hitSet.Add(Random().NextInt(totalDocs));
                    }

                    int[] docIds = hitSet.ToArray();
                    ReaderUtil.PartitionedHits partitioned = ReaderUtil.PartitionByLeaf(docIds, leaves);
                    int[][] docIdsByLeaf = partitioned.docIdsByLeaf;
                    int[][] ordinalsByLeaf = partitioned.ordinalsByLeaf;

                    AssertEquals(numSegments, docIdsByLeaf.Length);
                    AssertEquals(numSegments, ordinalsByLeaf.Length);

                    // Total hits preserved.
                    int totalResultDocs = DummyArrays.Stream(docIdsByLeaf).MapToInt(a => a.Length).Sum();
                    AssertEquals(docIds.Length, totalResultDocs);
                    for (int leafIdx = 0; leafIdx < docIdsByLeaf.Length; leafIdx++)
                    {
                        int[] leafDocs = docIdsByLeaf[leafIdx];
                        int[] leafOrds = ordinalsByLeaf[leafIdx];
                        AssertEquals(leafDocs.Length, leafOrds.Length);
                        LeafReaderContext leaf = leaves[leafIdx];
                        int docBase = leaf.docBase;
                        int maxDoc = leaf.Reader().MaxDoc();
                        for (int i = 0; i < leafDocs.Length; i++)
                        {
                            int docId = leafDocs[i];
                            // docId belongs to this leaf
                            AssertTrue(docId >= docBase && docId < docBase + maxDoc);
                            // sorted ascending within leaf
                            if (i > 0)
                            {
                                AssertTrue(leafDocs[i] > leafDocs[i - 1]);
                            }
                            // ordinal points back to the original input
                            AssertEquals(docIds[leafOrds[i]], docId);
                        }
                    }
                }
            }
        }
    }
}