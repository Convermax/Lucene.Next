using static Lucene.Util.Automaton.Operations;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;
using Lucene.Util.Automaton;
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
using System.Collections;

namespace Lucene.Util.Graph;
public sealed class GraphTokenStreamFiniteStrings
{
    /// <summary>
    /// Maximum level of recursion allowed in recursive operations.
    /// </summary>
    private static readonly int MAX_RECURSION_LEVEL = 1000;
    private AttributeSource[] tokens = new AttributeSource[4];
    private readonly Lucene.Util.Automaton.Automaton det;
    private readonly Transition transition = new Transition();
    private class FiniteStringsTokenStream : TokenStream
    {
        private readonly IntsRef ids;
        private readonly int end;
        private int offset;
        internal FiniteStringsTokenStream(IntsRef ids, GraphTokenStreamFiniteStrings pclass) : base(pclass.tokens[0].CloneAttributes())
        {
            if (!(ids != null))
                Debug.Fail("ids!=null");
            this.pclass = pclass;
            this.ids = ids;
            this.offset = ids.offset;
            this.end = ids.offset + ids.length;
        }

        public override bool IncrementToken()
        {
            if (offset < end)
            {
                ClearAttributes();
                int id = ids.ints[offset];
                this.pclass.tokens[id].CopyTo(this);
                offset++;
                return true;
            }

            return false;
        }

        private readonly GraphTokenStreamFiniteStrings pclass;
    }

    public GraphTokenStreamFiniteStrings(TokenStream @in)
    {
        Lucene.Util.Automaton.Automaton aut = Build(@in);
        this.det = Operations.RemoveDeadStates(Operations.Determinize(aut, DEFAULT_DETERMINIZE_WORK_LIMIT));
    }

    /// <summary>
    /// Returns whether the provided state is the start of multiple side paths of different length (eg:
    /// new york, ny)
    /// </summary>
    public bool HasSidePath(int state)
    {
        int numT = det.InitTransition(state, transition);
        if (numT <= 1)
        {
            return false;
        }

        det.GetNextTransition(transition);
        int dest = transition.dest;
        for (int i = 1; i < numT; i++)
        {
            det.GetNextTransition(transition);
            if (dest != transition.dest)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the list of tokens that start at the provided state
    /// </summary>
    public IList<AttributeSource> GetTerms(int state)
    {
        int numT = det.InitTransition(state, transition);
        IList<AttributeSource> tokens = new List<AttributeSource>();
        for (int i = 0; i < numT; i++)
        {
            det.GetNextTransition(transition);
            tokens.AddAll(DummyArrays.AsList(this.tokens).SubList(transition.min, transition.max + 1));
        }

        return tokens;
    }

    /// <summary>
    /// Returns the list of terms that start at the provided state
    /// </summary>
    public Term[] GetTerms(string field, int state)
    {
        return GetTerms(state).Stream().Map(((s) => new Term(field, s.AddAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute)).GetBytesRef()))).ToArray();
    }

    /// <summary>
    /// Get all finite strings from the automaton.
    /// </summary>
    public IEnumerator<TokenStream> GetFiniteStrings()
    {
        return GetFiniteStrings(0, -1);
    }

    /// <summary>
    /// Get all finite strings that start at {@code startState} and end at {@code endState}.
    /// </summary>
    public IEnumerator<TokenStream> GetFiniteStrings(int startState, int endState)
    {
        FiniteStringsIterator it = new FiniteStringsIterator(det, startState, endState);
        return new AnonymousIEnumerator(it, this);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<TokenStream>
    {
        internal IntsRef current;
        internal bool finished = false;
        public bool HasNext()
        {
            if (finished == false && current == null)
            {
                current = it.Next();
                if (current == null)
                {
                    finished = true;
                }
            }

            return current != null;
        }

        public TokenStream Next()
        {
            if (current == null)
            {
                HasNext();
            }

            TokenStream next = new FiniteStringsTokenStream(current, pclass);
            current = null;
            return next;
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }

        private readonly FiniteStringsIterator it;

        public TokenStream Current => throw new NotImplementedException();

        object IEnumerator.Current => throw new NotImplementedException();


        private readonly GraphTokenStreamFiniteStrings pclass;
        public AnonymousIEnumerator(FiniteStringsIterator it, GraphTokenStreamFiniteStrings pclass)
        {
            this.it = it;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Returns the articulation points (or cut vertices) of the graph:
    /// https://en.wikipedia.org/wiki/Biconnected_component
    /// </summary>
    public int[] ArticulationPoints()
    {
        if (det.GetNumStates() == 0)
        {
            return new int[0];
        }

        //
        Automaton.Automaton.Builder undirect = new Automaton.Automaton.Builder();
        undirect.Copy(det);
        for (int i = 0; i < det.GetNumStates(); i++)
        {
            int numT = det.InitTransition(i, transition);
            for (int j = 0; j < numT; j++)
            {
                det.GetNextTransition(transition);
                undirect.AddTransition(transition.dest, i, transition.min);
            }
        }

        int numStates = det.GetNumStates();
        System.BitSet visited = new System.BitSet(numStates);
        int[] depth = new int[det.GetNumStates()];
        int[] low = new int[det.GetNumStates()];
        int[] parent = new int[det.GetNumStates()];
        DummyArrays.Fill(parent, -1);
        IntArrayList points = new IntArrayList();
        ArticulationPointsRecurse(undirect.Finish(), 0, 0, depth, low, parent, visited, points);
        return points.Reverse().ToArray();
    }

    /// <summary>
    /// Build an automaton from the provided {@link TokenStream}.
    /// </summary>
    private Lucene.Util.Automaton.Automaton Build(TokenStream @in)
    {
        Automaton.Automaton.Builder builder = new Automaton.Automaton.Builder();
        PositionIncrementAttribute posIncAtt = @in.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        PositionLengthAttribute posLengthAtt = @in.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        @in.Reset();
        int pos = -1;
        int prevIncr = 1;
        int state = -1;
        int id = -1;
        int gap = 0;
        while (@in.IncrementToken())
        {
            int currentIncr = posIncAtt.GetPositionIncrement();
            if (pos == -1 && currentIncr < 1)
            {
                throw new InvalidOperationException("Malformed TokenStream, start token can't have increment less than 1");
            }

            if (currentIncr == 0)
            {
                if (gap > 0)
                {
                    pos -= gap;
                }
            }
            else
            {
                pos++;
                gap = currentIncr - 1;
            }

            int endPos = pos + posLengthAtt.GetPositionLength() + gap;
            while (state < endPos)
            {
                state = builder.CreateState();
            }

            id++;
            if (tokens.Length < id + 1)
            {
                tokens = ArrayUtil.Grow(tokens, id + 1);
            }

            tokens[id] = @in.CloneAttributes();
            builder.AddTransition(pos, endPos, id);
            pos += gap;
            // we always produce linear token graphs from getFiniteStrings(), so we need to adjust
            // posLength and posIncrement accordingly
            tokens[id].AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute)).SetPositionLength(1);
            if (currentIncr == 0)
            {
                // stacked token should have the same increment as original token at this position
                tokens[id].AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute)).SetPositionIncrement(prevIncr);
            }

            // only save last increment on non-zero increment in case we have multiple stacked tokens
            if (currentIncr > 0)
            {
                prevIncr = currentIncr;
            }
        }

        @in.End();
        if (state != -1)
        {
            builder.SetAccept(state, true);
        }

        return builder.Finish();
    }

    private static void ArticulationPointsRecurse(Lucene.Util.Automaton.Automaton a, int state, int d, int[] depth, int[] low, int[] parent, System.BitSet visited, IntArrayList points)
    {
        visited.Set(state);
        depth[state] = d;
        low[state] = d;
        int childCount = 0;
        bool isArticulation = false;
        Transition t = new Transition();
        int numT = a.InitTransition(state, t);
        for (int i = 0; i < numT; i++)
        {
            a.GetNextTransition(t);
            if (visited[t.dest] == false)
            {
                parent[t.dest] = state;
                if (d < MAX_RECURSION_LEVEL)
                {
                    ArticulationPointsRecurse(a, t.dest, d + 1, depth, low, parent, visited, points);
                }
                else
                {
                    throw new ArgumentException("Exceeded maximum recursion level during graph analysis");
                }

                childCount++;
                if (low[t.dest] >= depth[state])
                {
                    isArticulation = true;
                }

                low[state] = Math.Min(low[state], low[t.dest]);
            }
            else if (t.dest != parent[state])
            {
                low[state] = Math.Min(low[state], depth[t.dest]);
            }
        }

        if ((parent[state] != -1 && isArticulation) || (parent[state] == -1 && childCount > 1))
        {
            points.Add(state);
        }
    }
}