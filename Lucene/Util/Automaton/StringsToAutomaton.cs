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
using System.Runtime.CompilerServices;

namespace Lucene.Util.Automaton;
internal sealed class StringsToAutomaton
{
    /// <summary>
    /// The default constructor is private. Use static methods directly.
    /// </summary>
    private StringsToAutomaton() : base()
    {
    }

    /// <summary>
    /// DFSA state with <code>char</code> labels on transitions.
    /// </summary>
    private sealed class State
    {
        /// <summary>
        /// An empty set of labels.
        /// </summary>
        private static readonly int[] NO_LABELS = new int[0];
        /// <summary>
        /// An empty set of states.
        /// </summary>
        private static readonly State[] NO_STATES = new State[0];
        /// <summary>
        /// Labels of outgoing transitions. Indexed identically to {@link #states}. Labels must be sorted
        /// lexicographically.
        /// </summary>
        internal int[] labels = NO_LABELS;
        /// <summary>
        /// States reachable from outgoing transitions. Indexed identically to {@link #labels}.
        /// </summary>
        internal State[] states = NO_STATES;
        /// <summary>
        /// <code>true</code> if this state corresponds to the end of at least one input sequence.
        /// </summary>
        internal bool is_final;
        /// <summary>
        /// Returns the target state of a transition leaving this state and labeled with <code>label
        /// </code>. If no such transition exists, returns <code>null</code>.
        /// </summary>
        internal State GetState(int label)
        {
            int index = DummyArrays.BinarySearch(labels, label);
            return index >= 0 ? states[index] : null;
        }

        /// <summary>
        /// Two states are equal if:
        /// 
        /// <ul>
        ///   <li>they have an identical number of outgoing transitions, labeled with the same labels
        ///   <li>corresponding outgoing transitions lead to the same states (to states with an identical
        ///       right-language).
        /// </ul>
        /// </summary>
        public override bool Equals(object obj)
        {
            State other = (State)(obj);
            return is_final == other.is_final && DummyArrays.Equals(this.labels, other.labels) && ReferenceEquals(this.states, other.states);
        }

        /// <summary>
        /// Compute the hash code of the <i>current</i> status of this state.
        /// </summary>
        public override int GetHashCode()
        {
            int hash = is_final ? 1 : 0;
            hash ^= hash * 31 + this.labels.Length;
            foreach (int c in this.labels)
                hash ^= hash * 31 + c;
            /*
             * Compare the right-language of this state using reference-identity of
             * outgoing states. This is possible because states are interned (stored
             * in registry) and traversed in post-order, so any outgoing transitions
             * are already interned.
             */
            foreach (State s in this.states)
            {
                hash ^= s.GetHashCode();
            }

            return hash;
        }

        /// <summary>
        /// Return <code>true</code> if this state has any children (outgoing transitions).
        /// </summary>
        internal bool HasChildren()
        {
            return labels.Length > 0;
        }

        /// <summary>
        /// Create a new outgoing transition labeled <code>label</code> and return the newly created
        /// target state for this transition.
        /// </summary>
        internal State NewState(int label)
        {
            if (Asserts.Enabled && !(DummyArrays.BinarySearch(labels, label) < 0))
                throw new InvalidOperationException("State already has transition labeled: " + label);
            labels = ArrayUtil.GrowExact(labels, labels.Length + 1);
            states = ArrayUtil.GrowExact(states, states.Length + 1);
            labels[labels.Length - 1] = label;
            return states[states.Length - 1] = new State();
        }

        /// <summary>
        /// Return the most recent transitions's target state.
        /// </summary>
        internal State LastChild()
        {
            if (Asserts.Enabled && !(HasChildren()))
                throw new InvalidOperationException("No outgoing transitions.");
            return states[states.Length - 1];
        }

        /// <summary>
        /// Return the associated state if the most recent transition is labeled with <code>label</code>.
        /// </summary>
        internal State LastChild(int label)
        {
            int index = labels.Length - 1;
            State s = null;
            if (index >= 0 && labels[index] == label)
            {
                s = states[index];
            }

            if (Asserts.Enabled && !(s == GetState(label)))
                throw new InvalidOperationException("s==GetState(label)");
            return s;
        }

        /// <summary>
        /// Replace the last added outgoing transition's target state with the given state.
        /// </summary>
        internal void ReplaceLastChild(State state)
        {
            if (Asserts.Enabled && !(HasChildren()))
                throw new InvalidOperationException("No outgoing transitions.");
            states[states.Length - 1] = state;
        }

        /// <summary>
        /// Compare two lists of objects for reference-equality.
        /// </summary>
        private static bool ReferenceEquals(object[] a1, object[] a2)
        {
            if (a1.Length != a2.Length)
            {
                return false;
            }

            for (int i = 0; i < a1.Length; i++)
            {
                if (a1[i] != a2[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// A "registry" for state interning.
    /// </summary>
    private Dictionary<State, State> stateRegistry = new Dictionary<State, State>();
    /// <summary>
    /// Root automaton state.
    /// </summary>
    private readonly State root = new State();
    /// <summary>
    /// Used for input order checking (only through assertions right now)
    /// </summary>
    private BytesRefBuilder previous;
    /// <summary>
    /// Copy <code>current</code> into an internal buffer.
    /// </summary>
    private bool SetPrevious(BytesRef current)
    {
        if (previous == null)
        {
            previous = new BytesRefBuilder();
        }

        previous.CopyBytes(current);
        return true;
    }

    /// <summary>
    /// Internal recursive traversal for conversion.
    /// </summary>
    private static int Convert(Automaton.Builder a, State s, IdentityHashMap<State, int> visited)
    {
        bool has = visited.TryGetValue(s, out int converted);
        if (has)
        {
            return converted;
        }

        converted = a.CreateState();
        a.SetAccept(converted, s.is_final);
        visited.Put(s, converted);
        int i = 0;
        int[] labels = s.labels;
        foreach (StringsToAutomaton.State target in s.states)
        {
            a.AddTransition(converted, Convert(a, target, visited), labels[i++]);
        }

        return converted;
    }

    /// <summary>
    /// Called after adding all terms. Performs final minimization and converts to a standard {@link
    /// Automaton} instance.
    /// </summary>
    private Lucene.Util.Automaton.Automaton CompleteAndConvert()
    {
        // Final minimization:
        if (this.stateRegistry == null)
            throw new InvalidOperationException();
        if (root.HasChildren())
            ReplaceOrRegister(root);
        stateRegistry = null;
        // Convert:
        Automaton.Builder a = new Automaton.Builder();
        Convert(a, root, new IdentityHashMap<State, int>());
        return a.Finish();
    }

    /// <summary>
    /// Build a minimal, deterministic automaton from a sorted list of {@link BytesRef} representing
    /// strings in UTF-8. These strings must be binary-sorted. Creates an {@link Automaton} with either
    /// UTF-8 codepoints as transition labels or binary (compiled) transition labels based on {@code
    /// asBinary}.
    /// </summary>
    internal static Lucene.Util.Automaton.Automaton Build(IEnumerable<BytesRef> input, bool asBinary)
    {
        StringsToAutomaton builder = new StringsToAutomaton();
        foreach (BytesRef b in input)
        {
            builder.Add(b, asBinary);
        }

        return builder.CompleteAndConvert();
    }

    /// <summary>
    /// Build a minimal, deterministic automaton from a sorted list of {@link BytesRef} representing
    /// strings in UTF-8. These strings must be binary-sorted. Creates an {@link Automaton} with either
    /// UTF-8 codepoints as transition labels or binary (compiled) transition labels based on {@code
    /// asBinary}.
    /// </summary>
    internal static Lucene.Util.Automaton.Automaton Build(BytesRefIterator input, bool asBinary)
    {
        StringsToAutomaton builder = new StringsToAutomaton();
        for (BytesRef b = input.Next(); b != null; b = input.Next())
        {
            builder.Add(b, asBinary);
        }

        return builder.CompleteAndConvert();
    }

    private void Add(BytesRef current, bool asBinary)
    {
        if (current.length > Automata.MAX_STRING_UNION_TERM_LENGTH)
        {
            throw new ArgumentException("This builder doesn't allow terms that are larger than " + Automata.MAX_STRING_UNION_TERM_LENGTH + " UTF-8 bytes, got " + current);
        }

        if (Asserts.Enabled && !(stateRegistry != null))
            throw new InvalidOperationException("Automaton already built.");
        if (previous != null && previous.Get().CompareTo(current) > 0)
        {
            throw new ArgumentException("Input must be in sorted UTF-8 order: " + previous.Get() + " >= " + current);
        }

        SetPrevious(current);
        // Reusable codepoint information if we're building a non-binary based automaton
        UnicodeUtil.UTF8CodePoint codePoint = null;
        // Descend in the automaton (find matching prefix).
        byte[] bytes = current.bytes;
        int pos = current.offset, max = current.offset + current.length;
        State next, state = root;
        if (asBinary)
        {
            while (pos < max && (next = state.LastChild(bytes[pos] & 0xff)) != null)
            {
                state = next;
                pos++;
            }
        }
        else
        {
            while (pos < max)
            {
                codePoint = UnicodeUtil.CodePointAt(bytes, pos, codePoint);
                next = state.LastChild(codePoint.codePoint);
                if (next == null)
                {
                    break;
                }

                state = next;
                pos += codePoint.numBytes;
            }
        }

        if (state.HasChildren())
            ReplaceOrRegister(state);
        // Add suffix
        if (asBinary)
        {
            while (pos < max)
            {
                state = state.NewState(bytes[pos] & 0xff);
                pos++;
            }
        }
        else
        {
            while (pos < max)
            {
                codePoint = UnicodeUtil.CodePointAt(bytes, pos, codePoint);
                state = state.NewState(codePoint.codePoint);
                pos += codePoint.numBytes;
            }
        }

        state.is_final = true;
    }

    /// <summary>
    /// Replace last child of <code>state</code> with an already registered state or stateRegistry the
    /// last child state.
    /// </summary>
    private void ReplaceOrRegister(State state)
    {
        State child = state.LastChild();
        if (child.HasChildren())
            ReplaceOrRegister(child);
        State? registered = stateRegistry.GetValueOrDefault(child);
        if (registered != null)
        {
            state.ReplaceLastChild(registered);
        }
        else
        {
            stateRegistry.Put(child, child);
        }
    }
}