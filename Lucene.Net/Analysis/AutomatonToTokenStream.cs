using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Analysis;
public class AutomatonToTokenStream
{
    private AutomatonToTokenStream()
    {
    }

    /// <summary>
    /// converts an automaton into a TokenStream. This is done by first Topo sorting the nodes in the
    /// Automaton. Nodes that have the same distance from the start are grouped together to form the
    /// position nodes for the TokenStream. The resulting TokenStream releases edges from the automaton
    /// as tokens in order from the position nodes. This requires the automaton be a finite DAG.
    /// </summary>
    /// <param name = "automaton">automaton to convert. Must be a finite DAG to avoid infinite loops!</param>
    /// <returns>TokenStream representation of automaton.</returns>
    public static TokenStream ToTokenStream(Org.Apache.Lucene.Util.Automaton.Automaton automaton)
    {
        IList<IntArrayList> positionNodes = new List();
        Transition[][] transitions = automaton.GetSortedTransitions();
        int[] indegree = new int[transitions.Length];
        for (int i = 0; i < transitions.Length; i++)
        {
            for (int edge = 0; edge < transitions[i].Length; edge++)
            {
                indegree[transitions[i][edge].dest] += 1;
            }
        }

        if (indegree[0] != 0)
        {
            throw new ArgumentException("Start node has incoming edges, creating cycle");
        }

        LinkedList<RemapNode> noIncomingEdges = new LinkedList();
        IntIntHashMap idToPos = new IntIntHashMap();
        noIncomingEdges.AddLast(new RemapNode(0, 0));
        while (noIncomingEdges.IsEmpty() == false)
        {
            RemapNode currState = noIncomingEdges.RemoveFirst();
            for (int i = 0; i < transitions[currState.id].Length; i++)
            {
                indegree[transitions[currState.id][i].dest] -= 1;
                if (indegree[transitions[currState.id][i].dest] == 0)
                {
                    noIncomingEdges.AddLast(new RemapNode(transitions[currState.id][i].dest, currState.pos + 1));
                }
            }

            if (positionNodes.Count == currState.pos)
            {
                IntArrayList posIncs = new IntArrayList();
                posIncs.Add(currState.id);
                positionNodes.Add(posIncs);
            }
            else
            {
                positionNodes[currState.pos].Add(currState.id);
            }

            idToPos.Put(currState.id, currState.pos);
        }

        for (int i = 0; i < indegree.Length; i++)
        {
            if (indegree[i] != 0)
            {
                throw new ArgumentException("Cycle found in automaton");
            }
        }

        IList<IList<EdgeToken>> edgesByLayer = new List();
        foreach (IntArrayList layer in positionNodes)
        {
            IList<EdgeToken> edges = new List();
            foreach (IntCursor state in layer)
            {
                foreach (Transition t in transitions[state.value])
                {
                    // each edge in the token stream can only be on value, though a transition takes a range.
                    for (int val = t.min; val <= t.max; val++)
                    {
                        int destLayer = idToPos[t.dest];
                        edges.Add(new EdgeToken(destLayer, val));
                        // If there's an intermediate accept state, add an edge to the terminal state.
                        if (automaton.IsAccept(t.dest) && destLayer != positionNodes.Count - 1)
                        {
                            edges.Add(new EdgeToken(positionNodes.Count - 1, val));
                        }
                    }
                }
            }

            edgesByLayer.Add(edges);
        }

        return new TopoTokenStream(edgesByLayer);
    }

    /// <summary>
    /// Token Stream that outputs tokens from a topo sorted graph.
    /// </summary>
    private class TopoTokenStream : TokenStream
    {
        private readonly IList<IList<EdgeToken>> edgesByPos;
        private int currentPos;
        private int currentEdgeIndex;
        private CharTermAttribute charAttr = AddAttribute(typeof(CharTermAttribute));
        private PositionIncrementAttribute incAttr = AddAttribute(typeof(PositionIncrementAttribute));
        private PositionLengthAttribute lenAttr = AddAttribute(typeof(PositionLengthAttribute));
        private OffsetAttribute offAttr = AddAttribute(typeof(OffsetAttribute));
        public TopoTokenStream(IList<IList<EdgeToken>> edgesByPos)
        {
            this.edgesByPos = edgesByPos;
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            while (currentPos < edgesByPos.Count && currentEdgeIndex == edgesByPos[currentPos].Count)
            {
                currentEdgeIndex = 0;
                currentPos += 1;
            }

            if (currentPos == edgesByPos.Count)
            {
                return false;
            }

            EdgeToken currentEdge = edgesByPos[currentPos][currentEdgeIndex];
            charAttr.Append((char)(currentEdge.value));
            incAttr.SetPositionIncrement(currentEdgeIndex == 0 ? 1 : 0);
            lenAttr.SetPositionLength(currentEdge.destination - currentPos);
            offAttr.SetOffset(currentPos, currentEdge.destination);
            currentEdgeIndex++;
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            ClearAttributes();
            currentPos = 0;
            currentEdgeIndex = 0;
        }

        public override void End()
        {
            ClearAttributes();
            incAttr.SetPositionIncrement(0);
            // -1 because we don't count the terminal state as a position in the TokenStream
            offAttr.SetOffset(edgesByPos.Count - 1, edgesByPos.Count - 1);
        }
    }

    /// <summary>
    /// Edge between position nodes. These edges will be output as tokens in the TokenStream
    /// </summary>
    private class EdgeToken
    {
        public readonly int destination;
        public readonly int value;
        public EdgeToken(int destination, int value)
        {
            this.destination = destination;
            this.value = value;
        }
    }

    /// <summary>
    /// Node that contains original node id and position in TokenStream
    /// </summary>
    private class RemapNode
    {
        public readonly int id;
        public readonly int pos;
        public RemapNode(int id, int pos)
        {
            this.id = id;
            this.pos = pos;
        }
    }
}