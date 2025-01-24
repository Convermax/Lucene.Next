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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Hnsw;
public class TestNeighborArray : LuceneTestCase
{
    public virtual void TestScoresDescOrder()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddInOrder(0, 1);
        neighbors.AddInOrder(1, 0.8F);
        InvalidOperationException ex = ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(2, 0.9F)));
        if (!(ex.GetMessage().StartsWith("Nodes are added in the incorrect order!")))
            throw new InvalidOperationException(ex.GetMessage());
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
        InvalidOperationException ex = ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(2, 0.15F)));
        if (!(ex.GetMessage().StartsWith("Nodes are added in the incorrect order!")))
            throw new InvalidOperationException(ex.GetMessage());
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
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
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
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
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

    public virtual void TestAddwithScoringFunction()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddOutOfOrder(1, Float.NaN);
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        neighbors.AddOutOfOrder(2, Float.NaN);
        neighbors.AddOutOfOrder(5, Float.NaN);
        neighbors.AddOutOfOrder(3, Float.NaN);
        neighbors.AddOutOfOrder(7, Float.NaN);
        neighbors.AddOutOfOrder(6, Float.NaN);
        neighbors.AddOutOfOrder(4, Float.NaN);
        int[] @unchecked = neighbors.Sort((TestRandomVectorScorer)(((nodeId) => 7 - nodeId + 1)));
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 1, 2, 3, 4, 5, 6, 7 }, neighbors);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors);
    }

    public virtual void TestAddwithScoringFunctionLargeOrd()
    {
        NeighborArray neighbors = new NeighborArray(10, true);
        neighbors.AddOutOfOrder(11, Float.NaN);
        ExpectThrows(typeof(InvalidOperationException), (() => neighbors.AddInOrder(1, 2)));
        neighbors.AddOutOfOrder(12, Float.NaN);
        neighbors.AddOutOfOrder(15, Float.NaN);
        neighbors.AddOutOfOrder(13, Float.NaN);
        neighbors.AddOutOfOrder(17, Float.NaN);
        neighbors.AddOutOfOrder(16, Float.NaN);
        neighbors.AddOutOfOrder(14, Float.NaN);
        int[] @unchecked = neighbors.Sort((TestRandomVectorScorer)(((nodeId) => 7 - nodeId + 11)));
        AssertArrayEquals(new int[] { 0, 1, 2, 3, 4, 5, 6 }, @unchecked);
        AssertNodesEqual(new int[] { 11, 12, 13, 14, 15, 16, 17 }, neighbors);
        AssertScoresEqual(new float[] { 7, 6, 5, 4, 3, 2, 1 }, neighbors);
    }

    private void AssertScoresEqual(float[] scores, NeighborArray neighbors)
    {
        for (int i = 0; i < scores.Length; i++)
        {
            AssertEquals(scores[i], neighbors.Scores()[i], 0.01F);
        }
    }

    private void AssertNodesEqual(int[] nodes, NeighborArray neighbors)
    {
        for (int i = 0; i < nodes.Length; i++)
        {
            AssertEquals(nodes[i], neighbors.Nodes()[i]);
        }
    }

    public interface TestRandomVectorScorer : RandomVectorScorer
    {
        int MaxOrd()
        {
            throw new NotSupportedException();
        }

        int OrdToDoc(int ord)
        {
            throw new NotSupportedException();
        }

        Bits GetAcceptOrds(Bits acceptDocs)
        {
            throw new NotSupportedException();
        }
    }
}