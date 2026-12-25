using Lucene.Analysis.TokenAttributes;
using Lucene.Internal.Hppc;
using Lucene.Util.Automaton;

namespace Lucene.Analysis;

/// <summary>
/// Converts an Automaton into a TokenStream.
/// </summary>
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
    public static TokenStream ToTokenStream(Automaton automaton)
    {
        IList<IntArrayList> positionNodes = new List<IntArrayList>();
        Transition[][] transitions = automaton.GetSortedTransitions();
        int[] indegree = new int[transitions.Length];
        for (int i = 0; i < transitions.Length; i++)
        {
            for (int edge = 0; edge < transitions[i].Length; edge++)
            {
                indegree[transitions[i][edge].Dest] += 1;
            }
        }

        if (indegree[0] != 0)
        {
            throw new ArgumentException("Start node has incoming edges, creating cycle");
        }

        ArrayDeque<RemapNode> noIncomingEdges = new ArrayDeque<RemapNode>();
        IntIntHashMap idToPos = new IntIntHashMap();
        noIncomingEdges.AddLast(new RemapNode(0, 0));
        while (!noIncomingEdges.IsEmpty)
        {
            RemapNode currState = noIncomingEdges.Remove();
            for (int i = 0; i < transitions[currState.Id].Length; i++)
            {
                indegree[transitions[currState.Id][i].Dest] -= 1;
                if (indegree[transitions[currState.Id][i].Dest] == 0)
                {
                    noIncomingEdges.AddLast(new RemapNode(transitions[currState.Id][i].Dest, currState.Pos + 1));
                }
            }

            if (positionNodes.Count == currState.Pos)
            {
                IntArrayList posIncs = new IntArrayList();
                posIncs.Add(currState.Id);
                positionNodes.Add(posIncs);
            }
            else
            {
                positionNodes[currState.Pos].Add(currState.Id);
            }

            idToPos.Put(currState.Id, currState.Pos);
        }

        for (int i = 0; i < indegree.Length; i++)
        {
            if (indegree[i] != 0)
            {
                throw new ArgumentException("Cycle found in automaton");
            }
        }

        IList<IList<EdgeToken>> edgesByLayer = new List<IList<EdgeToken>>();
        foreach (IntArrayList layer in positionNodes)
        {
            IList<EdgeToken> edges = new List<EdgeToken>();
            foreach (IntCursor state in layer)
            {
                foreach (Transition t in transitions[state.value])
                {
                    // each edge in the token stream can only be on value, though a transition takes a range.
                    for (int val = t.Min; val <= t.Max; val++)
                    {
                        int destLayer = idToPos[t.Dest];
                        edges.Add(new EdgeToken(destLayer, val));
                        // If there's an intermediate accept state, add an edge to the terminal state.
                        if (automaton.IsAccept(t.Dest) && destLayer != positionNodes.Count - 1)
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
        private ICharTermAttribute charAttr;
        private IPositionIncrementAttribute incAttr;
        private IPositionLengthAttribute lenAttr;
        private IOffsetAttribute offAttr;
        public TopoTokenStream(IList<IList<EdgeToken>> edgesByPos)
        {
            charAttr = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            incAttr = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            lenAttr = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
            offAttr = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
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
            charAttr.Append((char)currentEdge.Value);
            incAttr.PositionIncrement = currentEdgeIndex == 0 ? 1 : 0;
            lenAttr.PositionLength = currentEdge.Destination - currentPos;
            offAttr.SetOffset(currentPos, currentEdge.Destination);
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
            incAttr.PositionIncrement = 0;
            // -1 because we don't count the terminal state as a position in the TokenStream
            offAttr.SetOffset(edgesByPos.Count - 1, edgesByPos.Count - 1);
        }
    }

    /// <summary>
    /// Edge between position nodes. These edges will be output as tokens in the TokenStream
    /// </summary>
    private record EdgeToken(int Destination, int Value)
    {
    }

    /// <summary>
    /// Node that contains original node id and position in TokenStream
    /// </summary>
    private record RemapNode(int Id, int Pos)
    {
    }
}
