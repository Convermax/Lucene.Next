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

namespace Org.Apache.Lucene.Util.Automaton;
public class FiniteStringsIterator
{
    /// <summary>
    /// Empty string.
    /// </summary>
    private static readonly IntsRef EMPTY = new IntsRef();
    /// <summary>
    /// Automaton to create finite string from.
    /// </summary>
    private readonly Org.Apache.Lucene.Util.Automaton.Automaton a;
    /// <summary>
    /// The state where each path should stop or -1 if only accepted states should be final.
    /// </summary>
    private readonly int endState;
    /// <summary>
    /// Tracks which states are in the current path, for cycle detection.
    /// </summary>
    private readonly Org.Apache.Lucene.Util.BitSet pathStates;
    /// <summary>
    /// Builder for current finite string.
    /// </summary>
    private readonly IntsRefBuilder @string;
    /// <summary>
    /// Stack to hold our current state in the recursion/iteration.
    /// </summary>
    private PathNode[] nodes;
    /// <summary>
    /// Emit empty string?.
    /// </summary>
    private bool emitEmptyString;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "a">Automaton to create finite string from.</param>
    public FiniteStringsIterator(Org.Apache.Lucene.Util.Automaton.Automaton a) : this(a, 0, -1)
    {
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "a">Automaton to create finite string from.</param>
    /// <param name = "startState">The starting state for each path.</param>
    /// <param name = "endState">The state where each path should stop or -1 if only accepted states should be
    ///     final.</param>
    public FiniteStringsIterator(Org.Apache.Lucene.Util.Automaton.Automaton a, int startState, int endState)
    {
        this.a = a;
        this.endState = endState;
        this.nodes = new PathNode[16];
        for (int i = 0, end = nodes.Length; i < end; i++)
        {
            nodes[i] = new PathNode();
        }

        this.@string = new IntsRefBuilder();
        this.pathStates = new Org.Apache.Lucene.Util.BitSet(a.GetNumStates());
        this.@string.SetLength(0);
        this.emitEmptyString = a.IsAccept(0);
        // Start iteration with node startState.
        if (a.GetNumStates() > startState && a.GetNumTransitions(startState) > 0)
        {
            pathStates.Set(startState);
            nodes[0].ResetState(a, startState);
            @string.Append(startState);
        }
    }

    /// <summary>
    /// Generate next finite string. The return value is just valid until the next call of this method!
    /// </summary>
    /// <returns>Finite string or null, if no more finite strings are available.</returns>
    public virtual IntsRef Next()
    {
        // Special case the empty string, as usual:
        if (emitEmptyString)
        {
            emitEmptyString = false;
            return EMPTY;
        }

        for (int depth = @string.Length(); depth > 0;)
        {
            PathNode node = nodes[depth - 1];
            // Get next label leaving the current node:
            int label = node.NextLabel(a);
            if (label != -1)
            {
                @string.SetIntAt(depth - 1, label);
                int to = node.to;
                if (a.GetNumTransitions(to) != 0 && to != endState)
                {
                    // Now recurse: the destination of this transition has outgoing transitions:
                    if (pathStates[to])
                    {
                        throw new ArgumentException("automaton has cycles");
                    }

                    pathStates.Set(to);
                    // Push node onto stack:
                    GrowStack(depth);
                    nodes[depth].ResetState(a, to);
                    depth++;
                    @string.SetLength(depth);
                    @string.Grow(depth);
                }
                else if (endState == to || a.IsAccept(to))
                {
                    // This transition leads to an accept state, so we save the current string:
                    return @string.Get();
                }
            }
            else
            {
                // No more transitions leaving this state, pop/return back to previous state:
                int state = node.state;
                if (!(pathStates[state]))
                    Debug.Fail("pathStates[state]");
                pathStates.Clear(state);
                depth--;
                @string.SetLength(depth);
                if (a.IsAccept(state))
                {
                    // This transition leads to an accept state, so we save the current string:
                    return @string.Get();
                }
            }
        }

        // Finished iteration.
        return null;
    }

    /// <summary>
    /// Grow path stack, if required.
    /// </summary>
    private void GrowStack(int depth)
    {
        if (nodes.Length == depth)
        {
            PathNode[] newNodes = new PathNode[ArrayUtil.Oversize(nodes.Length + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(nodes, 0, newNodes, 0, nodes.Length);
            for (int i = depth, end = newNodes.Length; i < end; i++)
            {
                newNodes[i] = new PathNode();
            }

            nodes = newNodes;
        }
    }

    /// <summary>
    /// Nodes for path stack.
    /// </summary>
    private class PathNode
    {
        /// <summary>
        /// Which state the path node ends on, whose transitions we are enumerating.
        /// </summary>
        public int state;
        /// <summary>
        /// Which state the current transition leads to.
        /// </summary>
        public int to;
        /// <summary>
        /// Which transition we are on.
        /// </summary>
        public int transition;
        /// <summary>
        /// Which label we are on, in the min-max range of the current Transition
        /// </summary>
        public int label;
        private readonly Transition t = new Transition();
        public virtual void ResetState(Org.Apache.Lucene.Util.Automaton.Automaton a, int state)
        {
            if (!(a.GetNumTransitions(state) != 0))
                Debug.Fail("a.GetNumTransitions(state)!=0");
            this.state = state;
            transition = 0;
            a.GetTransition(state, 0, t);
            label = t.min;
            to = t.dest;
        }

        /// <summary>
        /// Returns next label of current transition, or advances to next transition and returns its
        /// first label, if current one is exhausted. If there are no more transitions, returns -1.
        /// </summary>
        public virtual int NextLabel(Org.Apache.Lucene.Util.Automaton.Automaton a)
        {
            if (label > t.max)
            {
                // We've exhaused the current transition's labels;
                // move to next transitions:
                transition++;
                if (transition >= a.GetNumTransitions(state))
                {
                    // We're done iterating transitions leaving this state
                    label = -1;
                    return -1;
                }

                a.GetTransition(state, transition, t);
                label = t.min;
                to = t.dest;
            }

            return label++;
        }
    }
}