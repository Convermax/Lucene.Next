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

namespace Lucene.Util.Hnsw;
public class TestNeighborArray : LuceneTestCase
{
    public virtual void TestScoresDescOrder()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddInOrder(0, 1);
        neighbors.AddInOrder(1, 0.8F);
        if (TEST_ASSERTS_ENABLED)
        {
            InvalidOperationException ex = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => neighbors.AddInOrder(2, 0.9F)));
            if (Asserts.Enabled && !(ex.GetMessage().StartsWith("Nodes are added in an incorrect order!")))
                throw new InvalidOperationException(ex.GetMessage());
        }

        neighbors.InsertSorted(3, 0.9F);
        AssertScoresEqual(new float[] { 1, 0.9F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 3, 1 }, neighbors);
        neighbors.InsertSorted(4, 1F);
        AssertScoresEqual(new float[] { 1, 1, 0.9F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 4, 3, 1 }, neighbors);
        neighbors.InsertSorted(5, 1.1F);
        AssertScoresEqual(new float[] { 1.1F, 1, 1, 0.9F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 3, 1 }, neighbors);
        neighbors.InsertSorted(6, 0.8F);
        AssertScoresEqual(new float[] { 1.1F, 1, 1, 0.9F, 0.8F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 3, 1, 6 }, neighbors);
        neighbors.InsertSorted(7, 0.8F);
        AssertScoresEqual(new float[] { 1.1F, 1, 1, 0.9F, 0.8F, 0.8F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 3, 1, 6, 7 }, neighbors);
        neighbors.RemoveIndex(2);
        AssertScoresEqual(new float[] { 1.1F, 1, 0.9F, 0.8F, 0.8F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 3, 1, 6, 7 }, neighbors);
        neighbors.RemoveIndex(0);
        AssertScoresEqual(new float[] { 1, 0.9F, 0.8F, 0.8F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 3, 1, 6, 7 }, neighbors);
        neighbors.RemoveIndex(4);
        AssertScoresEqual(new float[] { 1, 0.9F, 0.8F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 3, 1, 6 }, neighbors);
        neighbors.RemoveLast();
        AssertScoresEqual(new float[] { 1, 0.9F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 3, 1 }, neighbors);
        neighbors.InsertSorted(8, 0.9F);
        AssertScoresEqual(new float[] { 1, 0.9F, 0.9F, 0.8F }, neighbors);
        AssertNodesEqual(new int[] { 0, 3, 8, 1 }, neighbors);
    }

    public virtual void TestScoresAscOrder()
    {
        NeighborArray neighbors = new NeighborArray(10, false);
        neighbors.AddInOrder(0, 0.1F);
        neighbors.AddInOrder(1, 0.3F);
        if (TEST_ASSERTS_ENABLED)
        {
            InvalidOperationException ex = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => neighbors.AddInOrder(2, 0.15F)));
            if (Asserts.Enabled && !(ex.GetMessage().StartsWith("Nodes are added in an incorrect order!")))
                throw new InvalidOperationException(ex.GetMessage());
        }

        neighbors.InsertSorted(3, 0.3F);
        AssertScoresEqual(new float[] { 0.1F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 0, 1, 3 }, neighbors);
        neighbors.InsertSorted(4, 0.2F);
        AssertScoresEqual(new float[] { 0.1F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 0, 4, 1, 3 }, neighbors);
        neighbors.InsertSorted(5, 0.05F);
        AssertScoresEqual(new float[] { 0.05F, 0.1F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 1, 3 }, neighbors);
        neighbors.InsertSorted(6, 0.2F);
        AssertScoresEqual(new float[] { 0.05F, 0.1F, 0.2F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 6, 1, 3 }, neighbors);
        neighbors.InsertSorted(7, 0.2F);
        AssertScoresEqual(new float[] { 0.05F, 0.1F, 0.2F, 0.2F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 4, 6, 7, 1, 3 }, neighbors);
        neighbors.RemoveIndex(2);
        AssertScoresEqual(new float[] { 0.05F, 0.1F, 0.2F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 5, 0, 6, 7, 1, 3 }, neighbors);
        neighbors.RemoveIndex(0);
        AssertScoresEqual(new float[] { 0.1F, 0.2F, 0.2F, 0.3F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 0, 6, 7, 1, 3 }, neighbors);
        neighbors.RemoveIndex(4);
        AssertScoresEqual(new float[] { 0.1F, 0.2F, 0.2F, 0.3F }, neighbors);
        AssertNodesEqual(new int[] { 0, 6, 7, 1 }, neighbors);
        neighbors.RemoveLast();
        AssertScoresEqual(new float[] { 0.1F, 0.2F, 0.2F }, neighbors);
        AssertNodesEqual(new int[] { 0, 6, 7 }, neighbors);
        neighbors.InsertSorted(8, 0.01F);
        AssertScoresEqual(new float[] { 0.01F, 0.1F, 0.2F, 0.2F }, neighbors);
        AssertNodesEqual(new int[] { 8, 0, 6, 7 }, neighbors);
    }

    public virtual void TestSortAsc()
    {
        NeighborArray neighbors = new NeighborArray(10, false);
        neighbors.AddOutOfOrder(1, 2);
        // we disallow calling addInOrder after addOutOfOrder even if they're actual in order
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        }

        neighbors.AddOutOfOrder(2, 3);
        neighbors.AddOutOfOrder(5, 6);
        neighbors.AddOutOfOrder(3, 4);
        neighbors.AddOutOfOrder(7, 8);
        neighbors.AddOutOfOrder(6, 7);
        neighbors.AddOutOfOrder(4, 5);
        int[] @unchecked = neighbors.Sort(null);
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors);
        AssertScoresEqual(new float[] { 2, 3, 4, 5, 6, 7, 8 }, neighbors);
        NeighborArray neighbors2 = new NeighborArray(10, false);
        neighbors2.AddInOrder(0, 1);
        neighbors2.AddInOrder(1, 2);
        neighbors2.AddInOrder(4, 5);
        neighbors2.AddOutOfOrder(2, 3);
        neighbors2.AddOutOfOrder(6, 7);
        neighbors2.AddOutOfOrder(5, 6);
        neighbors2.AddOutOfOrder(3, 4);
        @unchecked = neighbors2.Sort(null);
        AssertArrayEquals(new int[] { 2, 3, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 0, 1, 2, 3, 4, 5, 6 }, neighbors2);
        AssertScoresEqual(new float[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors2);
    }

    public virtual void TestSortDesc()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddOutOfOrder(1, 7);
        // we disallow calling addInOrder after addOutOfOrder even if they're actual in order
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        }

        neighbors.AddOutOfOrder(2, 6);
        neighbors.AddOutOfOrder(5, 3);
        neighbors.AddOutOfOrder(3, 5);
        neighbors.AddOutOfOrder(7, 1);
        neighbors.AddOutOfOrder(6, 2);
        neighbors.AddOutOfOrder(4, 4);
        int[] @unchecked = neighbors.Sort(null);
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors);
        NeighborArray neighbors2 = new NeighborArray(10, true);
        neighbors2.AddInOrder(1, 7);
        neighbors2.AddInOrder(2, 6);
        neighbors2.AddInOrder(5, 3);
        neighbors2.AddOutOfOrder(3, 5);
        neighbors2.AddOutOfOrder(7, 1);
        neighbors2.AddOutOfOrder(6, 2);
        neighbors2.AddOutOfOrder(4, 4);
        @unchecked = neighbors2.Sort(null);
        AssertArrayEquals(new int[] { 2, 3, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors2);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors2);
    }

    public virtual void TestAddWithScoringFunction()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddOutOfOrder(1, Float.NaN);
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        }

        neighbors.AddOutOfOrder(2, Float.NaN);
        neighbors.AddOutOfOrder(5, Float.NaN);
        neighbors.AddOutOfOrder(3, Float.NaN);
        neighbors.AddOutOfOrder(7, Float.NaN);
        neighbors.AddOutOfOrder(6, Float.NaN);
        neighbors.AddOutOfOrder(4, Float.NaN);
        int[] @unchecked = neighbors.Sort(TestRandomVectorScorer.Create(((nodeId) => 7 - nodeId + 1)));
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors);
    }

    public virtual void TestAddWithScoringFunctionLargeOrd()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddOutOfOrder(11, Float.NaN);
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        }

        neighbors.AddOutOfOrder(12, Float.NaN);
        neighbors.AddOutOfOrder(15, Float.NaN);
        neighbors.AddOutOfOrder(13, Float.NaN);
        neighbors.AddOutOfOrder(17, Float.NaN);
        neighbors.AddOutOfOrder(16, Float.NaN);
        neighbors.AddOutOfOrder(14, Float.NaN);
        int[] @unchecked = neighbors.Sort(TestRandomVectorScorer.Create(((nodeId) => 7 - nodeId + 11)));
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 11, 12, 13, 14, 15, 16, 17 }, neighbors);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors);
    }

    public virtual void TestMaxSizeAddInOrder()
    {
        NeighborArray neighbors = new NeighborArray(3, true);
        neighbors.AddInOrder(0, 1.0F);
        neighbors.AddInOrder(1, 0.8F);
        neighbors.AddInOrder(2, 0.6F);
        // Should throw when trying to add beyond max size
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(3, 0.4F)));
        AssertScoresEqual(new float[] { 1.0F, 0.8F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 0, 1, 2 }, neighbors);
    }

    public virtual void TestMaxSizeAddOutOfOrder()
    {
        NeighborArray neighbors = new NeighborArray(3, true);
        neighbors.AddOutOfOrder(0, 0.8F);
        neighbors.AddOutOfOrder(1, 1.0F);
        neighbors.AddOutOfOrder(2, 0.6F);
        // Should throw when trying to add beyond max size
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddOutOfOrder(3, 0.4F)));
        // Sort to verify contents
        neighbors.Sort(null);
        AssertScoresEqual(new float[] { 1.0F, 0.8F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 1, 0, 2 }, neighbors);
    }

    public virtual void TestMaxSizeInsertSorted()
    {
        NeighborArray neighbors = new NeighborArray(3, true);
        neighbors.InsertSorted(0, 1.0F);
        neighbors.InsertSorted(1, 0.8F);
        neighbors.InsertSorted(2, 0.6F);
        // Should throw when trying to insert beyond max size
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.InsertSorted(3, 0.4F)));
        AssertScoresEqual(new float[] { 1.0F, 0.8F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 0, 1, 2 }, neighbors);
    }

    public virtual void TestMaxSizeMixedOperations()
    {
        NeighborArray neighbors = new NeighborArray(3, true);
        // Add first node
        neighbors.AddInOrder(0, 1.0F);
        // Add second node out of order
        neighbors.AddOutOfOrder(1, 0.8F);
        // Try to add third node in order - should fail because we used addOutOfOrder
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(2, 0.6F)));
        }

        // Add third node out of order
        neighbors.AddOutOfOrder(2, 0.6F);
        // Try to add fourth node - should fail due to max size
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddOutOfOrder(3, 0.4F)));
        // Sort to verify contents
        neighbors.Sort(null);
        AssertScoresEqual(new float[] { 1.0F, 0.8F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 0, 1, 2 }, neighbors);
    }

    public virtual void TestBoundaryValues()
    {
        // Test with empty array
        NeighborArray neighbors = new NeighborArray(3, true);
        AssertEquals(0, neighbors.Size());
        // Test with single element
        neighbors.AddInOrder(0, float.MaxValue);
        AssertScoresEqual(new float[] { float.MaxValue }, neighbors);
        AssertNodesEqual(new int[] { 0 }, neighbors);
        // Test with NaN values
        neighbors.Clear();
        neighbors.AddOutOfOrder(0, Float.NaN);
        neighbors.AddOutOfOrder(1, Float.NaN);
        AssertScoresEqual(new float[] { Float.NaN, Float.NaN }, neighbors);
        AssertNodesEqual(new int[] { 0, 1 }, neighbors);
    }

    public virtual void TestSortOrder()
    {
        // Test ascending order
        NeighborArray ascNeighbors = new NeighborArray(5, false);
        ascNeighbors.AddInOrder(0, 0.1F);
        ascNeighbors.AddInOrder(1, 0.2F);
        ascNeighbors.AddInOrder(2, 0.3F);
        AssertScoresEqual(new float[] { 0.1F, 0.2F, 0.3F }, ascNeighbors);
        // Test descending order
        NeighborArray descNeighbors = new NeighborArray(5, true);
        descNeighbors.AddInOrder(0, 0.3F);
        descNeighbors.AddInOrder(1, 0.2F);
        descNeighbors.AddInOrder(2, 0.1F);
        AssertScoresEqual(new float[] { 0.3F, 0.2F, 0.1F }, descNeighbors);
        // Test equal scores
        NeighborArray equalNeighbors = new NeighborArray(5, true);
        equalNeighbors.AddInOrder(0, 0.5F);
        equalNeighbors.AddInOrder(1, 0.5F);
        equalNeighbors.AddInOrder(2, 0.5F);
        AssertScoresEqual(new float[] { 0.5F, 0.5F, 0.5F }, equalNeighbors);
    }

    public virtual void TestRemoveOperations()
    {
        NeighborArray neighbors = new NeighborArray(5, true);
        neighbors.AddInOrder(0, 1.0F);
        neighbors.AddInOrder(1, 0.8F);
        neighbors.AddInOrder(2, 0.6F);
        neighbors.AddInOrder(3, 0.4F);
        // Test remove last
        neighbors.RemoveLast();
        AssertScoresEqual(new float[] { 1.0F, 0.8F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 0, 1, 2 }, neighbors);
        // Test remove middle
        neighbors.RemoveIndex(1);
        AssertScoresEqual(new float[] { 1.0F, 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 0, 2 }, neighbors);
        // Test remove first
        neighbors.RemoveIndex(0);
        AssertScoresEqual(new float[] { 0.6F }, neighbors);
        AssertNodesEqual(new int[] { 2 }, neighbors);
        // Test remove last remaining
        neighbors.RemoveLast();
        AssertEquals(0, neighbors.Size());
    }

    public virtual void TestClearOperation()
    {
        NeighborArray neighbors = new NeighborArray(5, true);
        neighbors.AddInOrder(0, 1.0F);
        neighbors.AddInOrder(1, 0.8F);
        neighbors.AddInOrder(2, 0.6F);
        // Test clear
        neighbors.Clear();
        AssertEquals(0, neighbors.Size());
        // Test adding after clear
        neighbors.AddInOrder(3, 1.0F);
        AssertScoresEqual(new float[] { 1.0F }, neighbors);
        AssertNodesEqual(new int[] { 3 }, neighbors);
    }

    public virtual void TestComplexOperations()
    {
        NeighborArray neighbors = new NeighborArray(5, true);
        // Add some nodes in order
        neighbors.AddInOrder(0, 1.0F);
        neighbors.AddInOrder(1, 0.8F);
        // Add some nodes out of order
        neighbors.AddOutOfOrder(2, 0.9F);
        neighbors.AddOutOfOrder(3, 0.7F);
        // Sort and verify
        neighbors.Sort(null);
        AssertScoresEqual(new float[] { 1.0F, 0.9F, 0.8F, 0.7F }, neighbors);
        AssertNodesEqual(new int[] { 0, 2, 1, 3 }, neighbors);
        // Remove some nodes
        neighbors.RemoveIndex(1);
        neighbors.RemoveLast();
        // Add more nodes
        neighbors.InsertSorted(4, 0.85F);
        neighbors.InsertSorted(5, 0.75F);
        // Final verification
        AssertScoresEqual(new float[] { 1.0F, 0.85F, 0.8F, 0.75F }, neighbors);
        AssertNodesEqual(new int[] { 0, 4, 1, 5 }, neighbors);
    }

    public virtual void TestScorerOperations()
    {
        NeighborArray neighbors = new NeighborArray(5, true);
        RandomVectorScorer scorer = TestRandomVectorScorer.Create(((nodeId) =>
        {
            switch (nodeId)
            {
                case 0:
                    return 1.0F;
                case 1:
                    return 0.8F;
                case 2:
                    return 0.9F;
                case 3:
                    return 0.7F;
                default:
                    return 0.0F;
                    break;
            }
        }));
        // Add nodes with NaN scores
        neighbors.AddOutOfOrder(0, Float.NaN);
        neighbors.AddOutOfOrder(1, Float.NaN);
        neighbors.AddOutOfOrder(2, Float.NaN);
        neighbors.AddOutOfOrder(3, Float.NaN);
        // Sort using scorer
        neighbors.Sort(scorer);
        AssertScoresEqual(new float[] { 1.0F, 0.9F, 0.8F, 0.7F }, neighbors);
        AssertNodesEqual(new int[] { 0, 2, 1, 3 }, neighbors);
    }

    public virtual void TestAddAndEnsureDiversityNoOverflow()
    {
        NeighborArray neighbors = new NeighborArray(3, true);

        float[][] values = new float[][] { new float[] { 1.0F, 0F }, new float[] { 0.9F, 0F }, new float[] { 0.8F, 0F } };
        Vector2dScorer scorer = new Vector2dScorer(values);

        neighbors.AddAndEnsureDiversity(1, scorer.Base(1), 0, scorer);
        neighbors.AddAndEnsureDiversity(2, scorer.Base(2), 0, scorer);

        // both nodes fit within capacity, no eviction
        AssertEquals(2, neighbors.Size());
        AssertScoresEqual(new float[] { scorer.Base(1), scorer.Base(2) }, neighbors);
        AssertNodesEqual(new int[] { 1, 2 }, neighbors);
    }

    public virtual void TestAddAndEnsureDiversityRemoveUncheckNode()
    {
        NeighborArray neighbors = new NeighborArray(3, true);

        float[][] values = new float[][] { new float[] { 1.0F, 0F }, new float[] { 0.9F, 0F }, new float[] { 0.8F, 0F }, new float[] { 1.5F, 0F } };
        Vector2dScorer scorer = new Vector2dScorer(values);

        neighbors.AddOutOfOrder(1, scorer.Base(1));
        neighbors.AddOutOfOrder(2, scorer.Base(2));
        neighbors.AddAndEnsureDiversity(3, scorer.Base(3), 0, scorer);

        // 2 is closer to 1 than to 0, so it is excluded as non-diverse; 3 survives
        AssertEquals(2, neighbors.Size());
        AssertScoresEqual(new float[] { scorer.Base(1), scorer.Base(3) }, neighbors);
        AssertNodesEqual(new int[] { 1, 3 }, neighbors);
    }

    public virtual void TestAddAndEnsureDiversityRemoveCheckNode()
    {
        NeighborArray neighbors = new NeighborArray(4, true);

        float[][] values = new float[][] { new float[] { 1.0F, 0F }, new float[] { 0.9F, 0F }, new float[] { 1.5F, 0F }, new float[] { 0.45F, 0F }, new float[] { 1.2F, 0F } };
        Vector2dScorer scorer = new Vector2dScorer(values);

        // addInOrder marks nodes as checked before the diversity scan runs
        neighbors.AddInOrder(1, scorer.Base(1));
        neighbors.AddInOrder(2, scorer.Base(2));
        neighbors.AddInOrder(3, scorer.Base(3));
        neighbors.AddAndEnsureDiversity(4, scorer.Base(4), 0, scorer);

        // 2 is closer to 4 than to 0, so it is excluded as non-diverse; 3 survives
        AssertEquals(3, neighbors.Size());
        AssertScoresEqual(new float[] { scorer.Base(1), scorer.Base(4), scorer.Base(3) }, neighbors);
        AssertNodesEqual(new int[] { 1, 4, 3 }, neighbors);
    }

    public virtual void TestAddAndEnsureDiversityFallback()
    {
        NeighborArray neighbors = new NeighborArray(3, true);

        float[][] values = new float[][] { new float[] { 0F, 0F }, new float[] { 0.1F, 0F }, new float[] { 0F, 0.4F }, new float[] { -0.2F, 0F } };
        Vector2dScorer scorer = new Vector2dScorer(values);

        neighbors.AddInOrder(1, scorer.Base(1));
        neighbors.AddInOrder(2, scorer.Base(2));
        neighbors.AddAndEnsureDiversity(3, scorer.Base(3), 0, scorer);

        // no node covers any other, so the fallback drops the worst base score (2)
        AssertEquals(2, neighbors.Size());
        AssertScoresEqual(new float[] { scorer.Base(1), scorer.Base(3) }, neighbors);
        AssertNodesEqual(new int[] { 1, 3 }, neighbors);
    }

    private void AssertScoresEqual(float[] scores, NeighborArray neighbors)
    {
        for (int i = 0; i < scores.Length; i++)
        {
            AssertEquals(scores[i], neighbors.GetScores(i), 0.01F);
        }
    }

    private void AssertNodesEqual(int[] nodes, NeighborArray neighbors)
    {
        for (int i = 0; i < nodes.Length; i++)
        {
            AssertEquals(nodes[i], neighbors.Nodes()[i]);
        }
    }

    public abstract class TestRandomVectorScorer : RandomVectorScorer
    {
        public int MaxOrd()
        {
            throw new NotSupportedException();
        }

        public int OrdToDoc(int ord)
        {
            throw new NotSupportedException();
        }

        public Bits GetAcceptOrds(Bits acceptDocs)
        {
            throw new NotSupportedException();
        }

        internal static RandomVectorScorer Create(Func<int, float> value)
        {
            return new DummyTestRandomVectorScorer(value);
        }

        public abstract float Score(int node);

        public class DummyTestRandomVectorScorer : TestRandomVectorScorer
        {
            private Func<int, float> score;

            public DummyTestRandomVectorScorer(Func<int, float> score)
            {
                this.score = score;
            }

            public override float Score(int node)
            {
                return score(node);
            }
        }
    }

    internal class Vector2dScorer : UpdateableRandomVectorScorer
    {
        private readonly float[][] points;
        private int current;

        internal Vector2dScorer(params float[][] points)
        {
            this.points = points;
        }

        /// <summary>
        /// Similarity from node 0 (the base) to node {@code i}.
        /// </summary>
        internal virtual float Base(int i)
        {
            return Score(points[0], points[i]);
        }

        private float Score(float[] a, float[] b)
        {
            return 1.0F - (Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]));
        }

        public virtual void SetScoringOrdinal(int node)
        {
            current = node;
        }

        public virtual float Score(int node)
        {
            return Score(points[current], points[node]);
        }

        public virtual int MaxOrd()
        {
            return points.Length;
        }
    }
}