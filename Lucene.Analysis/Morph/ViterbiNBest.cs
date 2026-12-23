using Lucene.Internal.Hppc;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Analysis.Morph.Viterbi;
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

namespace Lucene.Analysis.Morph;
public abstract class ViterbiNBest<T, U> : Viterbi<T, ViterbiNBest<T, U>.PositionNBest>
    where T: Token
    where U : MorphData
{
    protected readonly EnumMap<TokenType, Dictionary<U>> dictionaryMap = new EnumMap<TokenType, Dictionary<U>>(typeof(TokenType));
    // Allowable cost difference for N-best output:
    private int nBestCost = 0;
    protected Lattice<U> lattice = null;
    protected ViterbiNBest(TokenInfoFST fst, FST.BytesReader fstReader, BinaryDictionary<MorphData> dictionary, TokenInfoFST userFST, FST.BytesReader userFSTReader, Dictionary<MorphData> userDictionary, ConnectionCosts costs) : base(fst, fstReader, dictionary, userFST, userFSTReader, userDictionary, costs, typeof(ViterbiNBest<T, U>.PositionNBest))
    {
    }

    protected override void BacktraceNBest(Position endPosData, bool useEOS)
    {
        if (lattice == null)
        {
            lattice = new Lattice<U>();
        }

        int endPos = endPosData.GetPos();
        char[] fragment = buffer.Get(lastBackTracePos, endPos - lastBackTracePos);
        lattice.Setup(fragment, dictionaryMap, positions, lastBackTracePos, endPos, useEOS);
        lattice.MarkUnreachable();
        lattice.CalcLeftCost(costs);
        lattice.CalcRightCost(costs);
        int bestCost = lattice.BestCost();
        if (VERBOSE)
        {
            DummySystem.@out.Printf("DEBUG: 1-BEST COST: %d\n", bestCost);
        }

        foreach (IntCursor node in lattice.BestPathNodeList())
        {
            RegisterNode(node.value, fragment);
        }

        for (int n = 2;; ++n)
        {
            IntArrayList nbest = lattice.NBestNodeList(n);
            if (nbest.IsEmpty())
            {
                break;
            }

            int cost = lattice.Cost(nbest[0]);
            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: %d-BEST COST: %d\n", n, cost);
            }

            if (bestCost + nBestCost < cost)
            {
                break;
            }

            foreach (IntCursor node in nbest)
            {
                RegisterNode(node.value, fragment);
            }
        }

        if (VERBOSE)
        {
            lattice.DebugPrint();
        }
    }

    /// <summary>
    /// Add n-best tokens to the pending list.
    /// </summary>
    protected abstract void RegisterNode(int node, char[] fragment);
    protected override void FixupPendingList()
    {
        // Sort for removing same tokens.
        // USER token should be ahead from normal one.
        Collections.Sort(pending, WrapperUtils.Create<T>((a, b) =>
        {
            int aOff = a.GetOffset();
            int bOff = b.GetOffset();
            if (aOff != bOff)
            {
                return aOff - bOff;
            }

            int aLen = a.GetLength();
            int bLen = b.GetLength();
            if (aLen != bLen)
            {
                return aLen - bLen;
            }

            // order of Type is KNOWN, UNKNOWN, USER,
            // so we use reversed comparison here.
            return b.GetType().Ordinal() - a.GetType().Ordinal();
        }));
        // Remove same token.
        for (int i = 1; i < pending.Count; ++i)
        {
            Token a = pending[i - 1];
            Token b = pending[i];
            if (a.GetOffset() == b.GetOffset() && a.GetLength() == b.GetLength())
            {
                pending.Remove(i);
                // It is important to decrement "i" here, because a next may be removed.
                --i;
            }
        }

        // offset=>position map
        IntIntHashMap map = new IntIntHashMap();
        foreach (Token t in pending)
        {
            map.Put(t.GetOffset(), 0);
            map.Put(t.GetOffset() + t.GetLength(), 0);
        }

        // Get unique and sorted list of all edge position of tokens.
        int[] offsets = map.Keys().ToArray();
        DummyArrays.Sort(offsets);
        // setup all value of map.  It specifies N-th position from begin.
        for (int i = 0; i < offsets.Length; ++i)
        {
            map.Put(offsets[i], i);
        }

        // We got all position length now.
        foreach (Token t in pending)
        {
            t.SetPositionLength(map[t.GetOffset() + t.GetLength()] - map[t.GetOffset()]);
        }

        // Make PENDING to be reversed order to fit its usage.
        // If you would like to speedup, you can try reversed order sort
        // at first of this function.
        Collections.Reverse(pending);
    }

    protected virtual void SetNBestCost(int value)
    {
        nBestCost = value;
        outputNBest = 0 < nBestCost;
    }

    protected virtual int GetNBestCost()
    {
        return nBestCost;
    }

    public virtual int GetLatticeRootBase()
    {
        return lattice.GetRootBase();
    }

    public virtual int ProbeDelta(int start, int end)
    {
        return lattice.ProbeDelta(start, end);
    }

    /// <summary>
    /// {@link Viterbi.Position} extension; this holds all forward pointers to calculate n-best path.
    /// </summary>
    public sealed class PositionNBest : Viterbi.Position
    {
        // Only used when finding 2nd best segmentation under a
        // too-long token:
        internal int forwardCount;
        internal int[] forwardPos = new int[8];
        internal int[] forwardID = new int[8];
        internal int[] forwardIndex = new int[8];
        internal TokenType[] forwardType = new TokenType[8];
        private void GrowForward()
        {
            forwardPos = ArrayUtil.Grow(forwardPos, 1 + forwardCount);
            forwardID = ArrayUtil.Grow(forwardID, 1 + forwardCount);
            forwardIndex = ArrayUtil.Grow(forwardIndex, 1 + forwardCount);
            // NOTE: sneaky: grow separately because
            // ArrayUtil.grow will otherwise pick a different
            // length than the int[]s we just grew:
            TokenType[] newForwardType = new TokenType[forwardPos.Length];
            Array.Copy(forwardType, 0, newForwardType, 0, forwardType.Length);
            forwardType = newForwardType;
        }

        public void AddForward(int forwardPos, int forwardIndex, int forwardID, TokenType forwardType)
        {
            if (forwardCount == this.forwardID.Length)
            {
                GrowForward();
            }

            this.forwardPos[forwardCount] = forwardPos;
            this.forwardIndex[forwardCount] = forwardIndex;
            this.forwardID[forwardCount] = forwardID;
            this.forwardType[forwardCount] = forwardType;
            forwardCount++;
        }

        public override void Reset()
        {
            base.Reset();
            // forwardCount naturally resets after it runs:
            if (Asserts.Enabled && !(forwardCount == 0))
                throw new InvalidOperationException("pos=" + GetPos() + " forwardCount=" + forwardCount);
        }

        public int GetForwardCount()
        {
            return forwardCount;
        }

        public void SetForwardCount(int forwardCount)
        {
            this.forwardCount = forwardCount;
        }

        public TokenType GetForwardType(int index)
        {
            return forwardType[index];
        }

        public int GetForwardID(int index)
        {
            return forwardID[index];
        }

        public int GetForwardPos(int index)
        {
            return forwardPos[index];
        }

    }

    /// <summary>
    /// Yet another lattice data structure for keeping n-best path.
    /// </summary>
    protected sealed class Lattice<U>
        where U : MorphData
    {
        private char[] fragment;
        private EnumMap<TokenType, Dictionary<U>> dictionaryMap;
        private bool useEOS;
        private int rootCapacity = 0;
        private int rootSize = 0;
        private int rootBase = 0;
        // root pointers of node chain by leftChain_ that have same start offset.
        private int[] lRoot;
        // root pointers of node chain by rightChain_ that have same end offset.
        private int[] rRoot;
        private int capacity = 0;
        private int nodeCount = 0;
        // The variables below are elements of lattice node that indexed by node number.
        private TokenType[] nodeDicType;
        private int[] nodeWordID;
        // nodeMark - -1:excluded, 0:unused, 1:bestpath, 2:2-best-path, ... N:N-best-path
        private int[] nodeMark;
        private int[] nodeLeftID;
        private int[] nodeRightID;
        private int[] nodeWordCost;
        private int[] nodeLeftCost;
        private int[] nodeRightCost;
        // nodeLeftNode, nodeRightNode - are left/right node number with minimum cost path.
        private int[] nodeLeftNode;
        private int[] nodeRightNode;
        // nodeLeft, nodeRight - start/end offset
        private int[] nodeLeft;
        private int[] nodeRight;
        private int[] nodeLeftChain;
        private int[] nodeRightChain;
        public int GetNodeLeft(int node)
        {
            return nodeLeft[node];
        }

        public int GetNodeRight(int node)
        {
            return nodeRight[node];
        }

        public TokenType GetNodeDicType(int node)
        {
            return nodeDicType[node];
        }

        public int GetNodeWordID(int node)
        {
            return nodeWordID[node];
        }

        public int GetRootBase()
        {
            return rootBase;
        }

        private void SetupRoot(int baseOffset, int lastOffset)
        {
            if (Asserts.Enabled && !(baseOffset <= lastOffset))
                throw new InvalidOperationException("baseOffset<=lastOffset");
            int size = lastOffset - baseOffset + 1;
            if (rootCapacity < size)
            {
                int oversize = ArrayUtil.Oversize(size, sizeof(int));
                lRoot = new int[oversize];
                rRoot = new int[oversize];
                rootCapacity = oversize;
            }

            DummyArrays.Fill(lRoot, 0, size, -1);
            DummyArrays.Fill(rRoot, 0, size, -1);
            rootSize = size;
            rootBase = baseOffset;
        }

        // Reserve at least N nodes.
        private void Reserve(int n)
        {
            if (capacity < n)
            {
                int oversize = ArrayUtil.Oversize(n, sizeof(int));
                nodeDicType = new TokenType[oversize];
                nodeWordID = new int[oversize];
                nodeMark = new int[oversize];
                nodeLeftID = new int[oversize];
                nodeRightID = new int[oversize];
                nodeWordCost = new int[oversize];
                nodeLeftCost = new int[oversize];
                nodeRightCost = new int[oversize];
                nodeLeftNode = new int[oversize];
                nodeRightNode = new int[oversize];
                nodeLeft = new int[oversize];
                nodeRight = new int[oversize];
                nodeLeftChain = new int[oversize];
                nodeRightChain = new int[oversize];
                capacity = oversize;
            }
        }

        private void SetupNodePool(int n)
        {
            Reserve(n);
            nodeCount = 0;
            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: setupNodePool: n = %d\n", n);
                DummySystem.@out.Printf("DEBUG: setupNodePool: lattice.capacity = %d\n", capacity);
            }
        }

        private int AddNode(TokenType dicType, int wordID, int left, int right)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: addNode: dicType=%s, wordID=%d, left=%d, right=%d, str=%s\n", dicType.ToString(), wordID, left, right, left == -1 ? "BOS" : right == -1 ? "EOS" : new string (fragment, left, right - left));
            }

            if (Asserts.Enabled && !(nodeCount < capacity))
                throw new InvalidOperationException("nodeCount<capacity");
            if (Asserts.Enabled && !(left == -1 || right == -1 || left < right))
                throw new InvalidOperationException("left==-1||right==-1||left<right");
            if (Asserts.Enabled && !(left == -1 || (0 <= left && left < rootSize)))
                throw new InvalidOperationException("left==-1||(0<=left&&left<rootSize)");
            if (Asserts.Enabled && !(right == -1 || (0 <= right && right < rootSize)))
                throw new InvalidOperationException("right==-1||(0<=right&&right<rootSize)");
            int node = nodeCount++;
            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: addNode: node=%d\n", node);
            }

            nodeDicType[node] = dicType;
            nodeWordID[node] = wordID;
            nodeMark[node] = 0;
            if (wordID < 0)
            {
                nodeWordCost[node] = 0;
                nodeLeftCost[node] = 0;
                nodeRightCost[node] = 0;
                nodeLeftID[node] = 0;
                nodeRightID[node] = 0;
            }
            else
            {
                Dictionary<U> dic = dictionaryMap[dicType];
                nodeWordCost[node] = dic.GetWordCost(wordID);
                nodeLeftID[node] = dic.GetLeftId(wordID);
                nodeRightID[node] = dic.GetRightId(wordID);
            }

            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: addNode: wordCost=%d, leftID=%d, rightID=%d\n", nodeWordCost[node], nodeLeftID[node], nodeRightID[node]);
            }

            nodeLeft[node] = left;
            nodeRight[node] = right;
            if (0 <= left)
            {
                nodeLeftChain[node] = lRoot[left];
                lRoot[left] = node;
            }
            else
            {
                nodeLeftChain[node] = -1;
            }

            if (0 <= right)
            {
                nodeRightChain[node] = rRoot[right];
                rRoot[right] = node;
            }
            else
            {
                nodeRightChain[node] = -1;
            }

            return node;
        }

        // Sum of positions.get(i).count in [beg, end) range.
        // using stream:
        //   return IntStream.range(beg, end).map(i -> positions.get(i).count).sum();
        private int PositionCount(WrappedPositionArray<PositionNBest> positions, int beg, int end)
        {
            int count = 0;
            for (int i = beg; i < end; ++i)
            {
                count += positions[i].GetCount();
            }

            return count;
        }

        internal void Setup(char[] fragment, EnumMap<TokenType, Dictionary<U>> dictionaryMap, WrappedPositionArray<PositionNBest> positions, int prevOffset, int endOffset, bool useEOS)
        {
            if (Asserts.Enabled && !(positions[prevOffset].GetCount() == 1))
                throw new InvalidOperationException("positions[prevOffset].GetCount()==1");
            if (VERBOSE)
            {
                DummySystem.@out.Printf("DEBUG: setup: prevOffset=%d, endOffset=%d\n", prevOffset, endOffset);
            }

            this.fragment = fragment;
            this.dictionaryMap = dictionaryMap;
            this.useEOS = useEOS;
            // Initialize lRoot and rRoot.
            SetupRoot(prevOffset, endOffset);
            // "+ 2" for first/last record.
            SetupNodePool(PositionCount(positions, prevOffset + 1, endOffset + 1) + 2);
            // substitute for BOS = 0
            Position first = positions[prevOffset];
            if (AddNode(first.GetBackType(0), first.GetBackID(0), -1, 0) != 0)
            {
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("false");
            }

            // EOS = 1
            if (AddNode(TokenType.KNOWN, -1, endOffset - rootBase, -1) != 1)
            {
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("false");
            }

            for (int offset = endOffset; prevOffset < offset; --offset)
            {
                int right = offset - rootBase;
                // optimize: exclude disconnected nodes.
                if (0 <= lRoot[right])
                {
                    Position pos = positions[offset];
                    for (int i = 0; i < pos.GetCount(); ++i)
                    {
                        AddNode(pos.GetBackType(i), pos.GetBackID(i), pos.GetBackPos(i) - rootBase, right);
                    }
                }
            }
        }

        // set mark = -1 for unreachable nodes.
        internal void MarkUnreachable()
        {
            for (int index = 1; index < rootSize - 1; ++index)
            {
                if (rRoot[index] < 0)
                {
                    for (int node = lRoot[index]; 0 <= node; node = nodeLeftChain[node])
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Printf("DEBUG: markUnreachable: node=%d\n", node);
                        }

                        nodeMark[node] = -1;
                    }
                }
            }
        }

        private int ConnectionCost(ConnectionCosts costs, int left, int right)
        {
            int leftID = nodeLeftID[right];
            return ((leftID == 0 && !useEOS) ? 0 : costs.Get(nodeRightID[left], leftID));
        }

        internal void CalcLeftCost(ConnectionCosts costs)
        {
            for (int index = 0; index < rootSize; ++index)
            {
                for (int node = lRoot[index]; 0 <= node; node = nodeLeftChain[node])
                {
                    if (0 <= nodeMark[node])
                    {
                        int leastNode = -1;
                        int leastCost = int.MaxValue;
                        for (int leftNode = rRoot[index]; 0 <= leftNode; leftNode = nodeRightChain[leftNode])
                        {
                            if (0 <= nodeMark[leftNode])
                            {
                                int cost = nodeLeftCost[leftNode] + nodeWordCost[leftNode] + ConnectionCost(costs, leftNode, node);
                                if (cost < leastCost)
                                {
                                    leastCost = cost;
                                    leastNode = leftNode;
                                }
                            }
                        }

                        if (Asserts.Enabled && !(0 <= leastNode))
                            throw new InvalidOperationException("0<=leastNode");
                        nodeLeftNode[node] = leastNode;
                        nodeLeftCost[node] = leastCost;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Printf("DEBUG: calcLeftCost: node=%d, leftNode=%d, leftCost=%d\n", node, nodeLeftNode[node], nodeLeftCost[node]);
                        }
                    }
                }
            }
        }

        internal void CalcRightCost(ConnectionCosts costs)
        {
            for (int index = rootSize - 1; 0 <= index; --index)
            {
                for (int node = rRoot[index]; 0 <= node; node = nodeRightChain[node])
                {
                    if (0 <= nodeMark[node])
                    {
                        int leastNode = -1;
                        int leastCost = int.MaxValue;
                        for (int rightNode = lRoot[index]; 0 <= rightNode; rightNode = nodeLeftChain[rightNode])
                        {
                            if (0 <= nodeMark[rightNode])
                            {
                                int cost = nodeRightCost[rightNode] + nodeWordCost[rightNode] + ConnectionCost(costs, node, rightNode);
                                if (cost < leastCost)
                                {
                                    leastCost = cost;
                                    leastNode = rightNode;
                                }
                            }
                        }

                        if (Asserts.Enabled && !(0 <= leastNode))
                            throw new InvalidOperationException("0<=leastNode");
                        nodeRightNode[node] = leastNode;
                        nodeRightCost[node] = leastCost;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Printf("DEBUG: calcRightCost: node=%d, rightNode=%d, rightCost=%d\n", node, nodeRightNode[node], nodeRightCost[node]);
                        }
                    }
                }
            }
        }

        // Mark all nodes that have same text and different par-of-speech or reading.
        internal void MarkSameSpanNode(int refNode, int value)
        {
            int left = nodeLeft[refNode];
            int right = nodeRight[refNode];
            for (int node = lRoot[left]; 0 <= node; node = nodeLeftChain[node])
            {
                if (nodeRight[node] == right)
                {
                    nodeMark[node] = value;
                }
            }
        }

        internal IntArrayList BestPathNodeList()
        {
            IntArrayList list = new IntArrayList();
            for (int node = nodeRightNode[0]; node != 1; node = nodeRightNode[node])
            {
                list.Add(node);
                MarkSameSpanNode(node, 1);
            }

            return list;
        }

        internal int Cost(int node)
        {
            return nodeLeftCost[node] + nodeWordCost[node] + nodeRightCost[node];
        }

        internal IntArrayList NBestNodeList(int N)
        {
            IntArrayList list = new IntArrayList();
            int leastCost = int.MaxValue;
            int leastLeft = -1;
            int leastRight = -1;
            for (int node = 2; node < nodeCount; ++node)
            {
                if (nodeMark[node] == 0)
                {
                    int cost = Cost(node);
                    if (cost < leastCost)
                    {
                        leastCost = cost;
                        leastLeft = nodeLeft[node];
                        leastRight = nodeRight[node];
                        list.Clear();
                        list.Add(node);
                    }
                    else if (cost == leastCost && (nodeLeft[node] != leastLeft || nodeRight[node] != leastRight))
                    {
                        list.Add(node);
                    }
                }
            }

            foreach (IntCursor node in list)
            {
                MarkSameSpanNode(node.value, N);
            }

            return list;
        }

        internal int BestCost()
        {
            return nodeLeftCost[1];
        }

        internal int ProbeDelta(int start, int end)
        {
            int left = start - rootBase;
            int right = end - rootBase;
            if (left < 0 || rootSize < right)
            {
                return int.MaxValue;
            }

            int probedCost = int.MaxValue;
            for (int node = lRoot[left]; 0 <= node; node = nodeLeftChain[node])
            {
                if (nodeRight[node] == right)
                {
                    probedCost = Math.Min(probedCost, Cost(node));
                }
            }

            return probedCost - BestCost();
        }

        internal void DebugPrint()
        {
            if (VERBOSE)
            {
                for (int node = 0; node < nodeCount; ++node)
                {
                    DummySystem.@out.Printf("DEBUG NODE: node=%d, mark=%d, cost=%d, left=%d, right=%d\n", node, nodeMark[node], Cost(node), nodeLeft[node], nodeRight[node]);
                }
            }
        }
    }
}