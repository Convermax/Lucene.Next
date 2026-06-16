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
    public virtual void TestPartitionByLeafEmptyDocIds()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
        {
            writer.AddDocument(new Lucene.Document.Document());
            writer.AddDocument(new Lucene.Document.Document());
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                int[][] result = ReaderUtil.PartitionByLeaf(new ScoreDoc[0], leaves);
                AssertEquals(leaves.Count, result.Length);
                foreach (int[] leaf in result)
                {
                    AssertEquals(0, leaf.Length);
                }
            }
        }
    }

    public virtual void TestPartitionByLeafSingleSegment()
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
                AssertEquals(1, leaves.Count);
                ScoreDoc[] hits = new[]
                {
                    new ScoreDoc(0, 1F),
                    new ScoreDoc(3, 1F),
                    new ScoreDoc(5, 1F),
                    new ScoreDoc(9, 1F)
                };
                int[][] result = ReaderUtil.PartitionByLeaf(hits, leaves);
                AssertEquals(1, result.Length);
                AssertArrayEquals(new int[] { 0, 3, 5, 9 }, result[0]);
            }
        }
    }

    public virtual void TestPartitionByLeafMultipleSegments()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(new Lucene.Document.Document());
            }

            writer.Commit();
            // Create second segment
            for (int i = 0; i < 10; i++)
            {
                writer.AddDocument(new Lucene.Document.Document());
            }

            writer.Commit();
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                AssertEquals(2, leaves.Count);
                // Hits in both segments
                ScoreDoc[] hits = new[]
                {
                    new ScoreDoc(2, 1F),
                    new ScoreDoc(9, 1F),
                    new ScoreDoc(10, 1F),
                    new ScoreDoc(18, 1F)
                };
                int[][] result = ReaderUtil.PartitionByLeaf(hits, leaves);
                AssertEquals(2, result.Length);
                // First segment: docs 0-9
                AssertArrayEquals(new int[] { 2, 9 }, result[0]);
                // Second segment: docs 10-19
                AssertArrayEquals(new int[] { 10, 18 }, result[1]);
            }
        }
    }

    public virtual void TestPartitionByLeafSkipsSegmentsWithNoHits()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            // Create 3 segments
            for (int seg = 0; seg < 3; seg++)
            {
                for (int i = 0; i < 10; i++)
                {
                    writer.AddDocument(new Lucene.Document.Document());
                }

                writer.Commit();
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                IList<LeafReaderContext> leaves = reader.Leaves();
                AssertEquals(3, leaves.Count);
                // Hits only in first and third segment (skip middle)
                ScoreDoc[] hits = new[]
                {
                    new ScoreDoc(3, 1F),
                    new ScoreDoc(25, 1F)
                };
                int[][] result = ReaderUtil.PartitionByLeaf(hits, leaves);
                AssertEquals(3, result.Length);
                AssertArrayEquals(new int[] { 3 }, result[0]);
                // middle segment has no hits
                AssertEquals(0, result[1].Length);
                AssertArrayEquals(new int[] { 25 }, result[2]);
            }
        }
    }

    public virtual void TestPartitionByLeafRandomized()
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
                    // Generate random hits (0 to totalDocs inclusive - covers empty and all-match)
                    int numHits = Random().NextInt(totalDocs + 1);
                    HashSet<int> hitSet = new HashSet();
                    while (hitSet.Count < numHits)
                    {
                        hitSet.Add(Random().NextInt(totalDocs));
                    }

                    int[] docIds = hitSet.Stream().MapToInt(@int.IntValue()).ToArray();
                    ScoreDoc[] hits = new ScoreDoc[docIds.Length];
                    for (int i = 0; i < docIds.Length; i++)
                    {
                        hits[i] = new ScoreDoc(docIds[i], 1F);
                    }

                    int[][] result = ReaderUtil.PartitionByLeaf(hits, leaves);
                    // Verify: result length matches leaves
                    AssertEquals(numSegments, result.Length);
                    // Verify: total hits preserved
                    int totalResultDocs = DummyArrays.Stream(result).MapToInt(((a) => a.length)).Sum();
                    AssertEquals(docIds.Length, totalResultDocs);
                    // Verify: each doc in correct leaf and sorted
                    for (int leafIdx = 0; leafIdx < result.Length; leafIdx++)
                    {
                        int[] leafDocs = result[leafIdx];
                        LeafReaderContext leaf = leaves[leafIdx];
                        int docBase = leaf.docBase;
                        int maxDoc = leaf.Reader().MaxDoc();
                        for (int i = 0; i < leafDocs.Length; i++)
                        {
                            int docId = leafDocs[i];
                            AssertTrue(docId >= docBase && docId < docBase + maxDoc);
                            if (i > 0)
                            {
                                AssertTrue(leafDocs[i] > leafDocs[i - 1]);
                            }
                        }
                    }
                }
            }
        }
    }
}