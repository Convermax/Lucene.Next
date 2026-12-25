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
                indegree[transitions[i][edge].dest] += 1;
            }
        }

        if (indegree[0] != 0)
        {
            throw new ArgumentException("Start node has incoming edges, creating cycle");
        }

        ArrayDeque<RemapNode> noIncomingEdges = new ArrayDeque<RemapNode>();
        IntIntHashMap idToPos = new IntIntHashMap();
        noIncomingEdges.AddLast(new RemapNode(0, 0));
        while (!noIncomingEdges.IsEmpty())
        {
            RemapNode currState = noIncomingEdges.Remove();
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

        IList<IList<EdgeToken>> edgesByLayer = new List<IList<EdgeToken>>();
        foreach (IntArrayList layer in positionNodes)
        {
            IList<EdgeToken> edges = new List<EdgeToken>();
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
            charAttr.Append((char)currentEdge.value);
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
    private record EdgeToken(int destination, int value)
    {
    }

    /// <summary>
    /// Node that contains original node id and position in TokenStream
    /// </summary>
    private record RemapNode(int id, int pos)
    {
    }
}
