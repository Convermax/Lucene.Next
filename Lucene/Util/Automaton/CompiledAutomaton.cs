using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;

namespace Lucene.Util.Automaton;

/// <summary>
/// Immutable class holding compiled details for a given Automaton. The Automaton could either be
/// deterministic or non-deterministic, For deterministic automaton, it must not have dead states but
/// is not necessarily minimal. And will be executed using <see cref="ByteRunAutomaton"/> For
/// non-deterministic automaton, it will be executed using <see cref="NFARunAutomaton"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class CompiledAutomaton : Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(CompiledAutomaton));
    /// <summary>
    /// Automata are compiled into different internal forms for the most efficient execution depending
    /// upon the language they accept.
    /// </summary>
    public enum AUTOMATON_TYPE
    {
        /// <summary>
        /// Automaton that accepts no strings.
        /// </summary>
        NONE,
        /// <summary>
        /// Automaton that accepts all possible strings.
        /// </summary>
        ALL,
        /// <summary>
        /// Automaton that accepts only a single fixed string.
        /// </summary>
        SINGLE,
        /// <summary>
        /// Catch-all for any other automata.
        /// </summary>
        NORMAL
    }

    /// <summary>
    /// If simplify is true this will be the "simplified" type; else, this is NORMAL
    /// </summary>
    public readonly AUTOMATON_TYPE type;
    /// <summary>
    /// For <see cref="AUTOMATON_TYPE.SINGLE"/> this is the singleton term.
    /// </summary>
    public readonly BytesRef term;
    /// <summary>
    /// Matcher for quickly determining if a byte[] is accepted. only valid for <see cref="AUTOMATON_TYPE.NORMAL"/>.
    /// </summary>
    public readonly ByteRunAutomaton runAutomaton;
    /// <summary>
    /// Two dimensional array of transitions, indexed by state number for traversal. The state
    /// numbering is consistent with <c>RunAutomaton</c>. Only valid for <see cref="AUTOMATON_TYPE.NORMAL"/>.
    /// </summary>
    public readonly Automaton automaton;
    /// <summary>
    /// <para>
    /// Matcher directly run on a NFA, it will determinize the state on need and caches it, note that
    /// this field and <c>RunAutomaton</c> will not be non-null at the same time
    /// </para>
    /// <para>
    /// TODO: merge this with runAutomaton
    /// </para>
    /// </summary>
    internal readonly NFARunAutomaton nfaRunAutomaton;
    /// <summary>
    /// Shared common suffix accepted by the automaton. Only valid for <see cref="AUTOMATON_TYPE.NORMAL"/>,
    /// and only when the automaton accepts an infinite language. This will be null if the common
    /// prefix is length 0.
    /// </summary>
    public readonly BytesRef commonSuffixRef;
    /// <summary>
    /// Indicates if the automaton accepts a finite set of strings. Only valid for <see cref="AUTOMATON_TYPE.NORMAL"/>.
    /// </summary>
    public readonly bool finite;
    /// <summary>
    /// Which state, if any, accepts all suffixes, else -1.
    /// </summary>
    public readonly int sinkState;
    /// <summary>
    /// Create this, passing simplify=true, so that we try to simplify the automaton.
    /// </summary>
    public CompiledAutomaton(Automaton automaton) : this(automaton, false, true)
    {
    }

    /// <summary>
    /// Returns sink state, if present, else -1.
    /// </summary>
    private static int FindSinkState(Automaton automaton)
    {
        int numStates = automaton.GetNumStates();
        Transition t = new Transition();
        int foundState = -1;
        for (int s = 0; s < numStates; s++)
        {
            if (automaton.IsAccept(s))
            {
                int count = automaton.InitTransition(s, t);
                bool isSinkState = false;
                for (int i = 0; i < count; i++)
                {
                    automaton.GetNextTransition(t);
                    if (t.dest == s && t.min == 0 && t.max == 0xff)
                    {
                        isSinkState = true;
                        break;
                    }
                }

                if (isSinkState)
                {
                    foundState = s;
                    break;
                }
            }
        }

        return foundState;
    }

    /// <summary>
    /// Create this. If simplify is true, we run possibly expensive operations to determine if the
    /// automaton is one the cases in <see cref="Lucene.Util.Automaton.CompiledAutomaton.AUTOMATON_TYPE"/>. Set finite to true if
    /// the automaton is finite, otherwise set to false if infinite or you don't know.
    /// </summary>
    public CompiledAutomaton(Automaton automaton, bool finite, bool simplify) : this(automaton, finite, simplify, false)
    {
    }

    /// <summary>
    /// Create this. If simplify is true, we run possibly expensive operations to determine if the
    /// automaton is one the cases in <see cref="Lucene.Util.Automaton.CompiledAutomaton.AUTOMATON_TYPE"/>. Set finite to true if
    /// the automaton is finite, otherwise set to false if infinite or you don't know.
    /// </summary>
    public CompiledAutomaton(Automaton automaton, bool finite, bool simplify, bool isBinary)
    {
        if (automaton.GetNumStates() == 0)
        {
            automaton = new Automaton();
            automaton.CreateState();
        }

        // simplify requires a DFA
        if (simplify && automaton.IsDeterministic())
        {
            if (Operations.IsEmpty(automaton))
            {
                // matches nothing
                type = AUTOMATON_TYPE.NONE;
                term = null;
                commonSuffixRef = null;
                runAutomaton = null;
                this.automaton = null;
                this.finite = true;
                sinkState = -1;
                nfaRunAutomaton = null;
                return;
            }

            bool isTotal;
            // NOTE: only approximate, because automaton may not be minimal:
            if (isBinary)
            {
                isTotal = Operations.IsTotal(automaton, 0, 0xff);
            }
            else
            {
                isTotal = Operations.IsTotal(automaton);
            }

            if (isTotal)
            {
                // matches all possible strings
                type = AUTOMATON_TYPE.ALL;
                term = null;
                commonSuffixRef = null;
                runAutomaton = null;
                this.automaton = null;
                this.finite = false;
                sinkState = -1;
                nfaRunAutomaton = null;
                return;
            }

            IntsRef singleton = Operations.GetSingleton(automaton);
            if (singleton != null)
            {
                // matches a fixed string
                type = AUTOMATON_TYPE.SINGLE;
                commonSuffixRef = null;
                runAutomaton = null;
                this.automaton = null;
                this.finite = true;
                if (isBinary)
                {
                    term = StringHelper.IntsRefToBytesRef(singleton);
                }
                else
                {
                    term = new BytesRef(UnicodeUtil.NewString(singleton.ints, singleton.offset, singleton.length));
                }

                sinkState = -1;
                nfaRunAutomaton = null;
                return;
            }
        }

        type = AUTOMATON_TYPE.NORMAL;
        term = null;
        this.finite = finite;
        Automaton binary;
        if (isBinary)
        {
            // Caller already built binary automaton themselves, e.g. PrefixQuery
            // does this since it can be provided with a binary (not necessarily
            // UTF8!) term:
            binary = automaton;
        }
        else
        {
            // Incoming automaton is unicode, and we must convert to UTF8 to match what's in the index:
            binary = new UTF32ToUTF8().Convert(automaton);
        }

        // compute a common suffix for infinite DFAs, this is an optimization for "leading wildcard"
        // so don't burn cycles on it if the DFA is finite, or largeish
        if (this.finite || automaton.GetNumStates() + automaton.GetNumTransitions() > 1000)
        {
            commonSuffixRef = null;
        }
        else
        {
            BytesRef suffix = Operations.GetCommonSuffixBytesRef(binary);
            if (suffix.length == 0)
            {
                commonSuffixRef = null;
            }
            else
            {
                commonSuffixRef = suffix;
            }
        }

        if (automaton.IsDeterministic() == false && binary.IsDeterministic() == false)
        {
            this.automaton = null;
            this.runAutomaton = null;
            this.sinkState = -1;
            this.nfaRunAutomaton = new NFARunAutomaton(binary, 0x100);
        }
        else
        {
            // We already had a DFA (or threw exception), according to mike UTF32toUTF8 won't "blow up"
            binary = Operations.Determinize(binary, int.MaxValue);
            runAutomaton = new ByteRunAutomaton(binary, true, isBinary);
            this.automaton = runAutomaton.automaton;
            // TODO: this is a bit fragile because if the automaton is not minimized there could be more
            // than 1 sink state but auto-prefix will fail
            // to run for those:
            sinkState = FindSinkState(this.automaton);
            nfaRunAutomaton = null;
        }
    }

    private Transition transition = new Transition();
    private BytesRef AddTail(int state, BytesRefBuilder term, int idx, int leadLabel)
    {
        // System.out.println("addTail state=" + state + " term=" + term.utf8ToString() + " idx=" + idx
        // + " leadLabel=" + (char) leadLabel);
        // System.out.println(automaton.toDot());
        // Find biggest transition that's < label
        // TODO: use binary search here
        int maxIndex = -1;
        int numTransitions = automaton.InitTransition(state, transition);
        for (int i = 0; i < numTransitions; i++)
        {
            automaton.GetNextTransition(transition);
            if (transition.min < leadLabel)
            {
                maxIndex = i;
            }
            else
            {
                // Transitions are always sorted
                break;
            }
        }

        if (Asserts.Enabled && !(maxIndex != -1))
            throw new InvalidOperationException("maxIndex!=-1");
        automaton.GetTransition(state, maxIndex, transition);
        // Append floorLabel
        int floorLabel;
        if (transition.max > leadLabel - 1)
        {
            floorLabel = leadLabel - 1;
        }
        else
        {
            floorLabel = transition.max;
        }

        // System.out.println("  floorLabel=" + (char) floorLabel);
        term.Grow(1 + idx);
        // if (DEBUG) System.out.println("  add floorLabel=" + (char) floorLabel + " idx=" + idx);
        term.SetByteAt(idx, (byte)floorLabel);
        state = transition.dest;
        // System.out.println("  dest: " + state);
        idx++;
        // Push down to last accept state
        while (true)
        {
            numTransitions = automaton.GetNumTransitions(state);
            if (numTransitions == 0)
            {
                // System.out.println("state=" + state + " 0 trans");
                if (Asserts.Enabled && !runAutomaton.IsAccept(state))
                    throw new InvalidOperationException("runAutomaton.IsAccept(state)");
                term.SetLength(idx);
                // if (DEBUG) System.out.println("  return " + term.utf8ToString());
                return term.Get();
            }
            else
            {
                // We are pushing "top" -- so get last label of
                // last transition:
                // System.out.println("get state=" + state + " numTrans=" + numTransitions);
                automaton.GetTransition(state, numTransitions - 1, transition);
                term.Grow(1 + idx);
                // if (DEBUG) System.out.println("  push maxLabel=" + (char) lastTransition.max + " idx=" +
                // idx);
                // System.out.println("  add trans dest=" + scratch.dest + " label=" + (char) scratch.max);
                term.SetByteAt(idx, (byte)transition.max);
                state = transition.dest;
                idx++;
            }
        }
    }

    // TODO: should this take startTerm too?  This way
    // Terms.intersect could forward to this method if type !=
    // NORMAL:
    /// <summary>
    /// Return a <see cref="TermsEnum"/> intersecting the provided <see cref="Terms"/> with the terms accepted by
    /// this automaton.
    /// </summary>
    public virtual TermsEnum GetTermsEnum(Terms terms)
    {
        switch (type)
        {
            case AUTOMATON_TYPE.NONE:
                return TermsEnum.EMPTY;
            case AUTOMATON_TYPE.ALL:
                return terms.GetEnumerator();
            case AUTOMATON_TYPE.SINGLE:
                return new SingleTermsEnum(terms.GetEnumerator(), term);
            case AUTOMATON_TYPE.NORMAL:
                return terms.Intersect(this, null);
            default:
                // unreachable
                throw new Exception("unhandled case");
        }
    }

    /// <summary>
    /// Report back to a QueryVisitor how this automaton matches terms
    /// </summary>
    public virtual void Visit(QueryVisitor visitor, Query parent, string field)
    {
        if (visitor.AcceptField(field))
        {
            switch (type)
            {
                case AUTOMATON_TYPE.NORMAL:
                    visitor.ConsumeTermsMatching(parent, field, this.GetByteRunnable);
                    break;
                case AUTOMATON_TYPE.NONE:
                    break;
                case AUTOMATON_TYPE.ALL:
                    visitor.ConsumeTermsMatching(parent, field, () => new ByteRunAutomaton(Automata.MakeAnyString()));
                    break;
                case AUTOMATON_TYPE.SINGLE:
                    visitor.ConsumeTerms(parent, new Term(field, term));
                    break;
            }
        }
    }

    /// <summary>
    /// Finds largest term accepted by this Automaton, that's &lt;= the provided input term. The result
    /// is placed in output; it's fine for output and input to point to the same bytes. The returned
    /// result is either the provided output, or null if there is no floor term (ie, the provided input
    /// term is before the first term accepted by this Automaton).
    /// </summary>
    public virtual BytesRef Floor(BytesRef input, BytesRefBuilder output)
    {
        int state = 0;
        // Special case empty string:
        if (input.length == 0)
        {
            if (runAutomaton.IsAccept(state))
            {
                output.Clear();
                return output.Get();
            }
            else
            {
                return null;
            }
        }

        IntArrayList stack = new IntArrayList();
        int idx = 0;
        while (true)
        {
            int label = input.bytes[input.offset + idx] & 0xff;
            int nextState = runAutomaton.Step(state, label);
            if (idx == input.length - 1)
            {
                if (nextState != -1 && runAutomaton.IsAccept(nextState))
                {
                    // Input string is accepted
                    output.Grow(1 + idx);
                    output.SetByteAt(idx, (byte)label);
                    output.SetLength(input.length);
                    // if (DEBUG) System.out.println("  input is accepted; return term=" +
                    // output.utf8ToString());
                    return output.Get();
                }
                else
                {
                    nextState = -1;
                }
            }

            if (nextState == -1)
            {
                // Pop back to a state that has a transition
                // <= our label:
                while (true)
                {
                    int numTransitions = automaton.GetNumTransitions(state);
                    if (numTransitions == 0)
                    {
                        if (Asserts.Enabled && !runAutomaton.IsAccept(state))
                            throw new InvalidOperationException("runAutomaton.IsAccept(state)");
                        output.SetLength(idx);
                        // if (DEBUG) System.out.println("  return " + output.utf8ToString());
                        return output.Get();
                    }
                    else
                    {
                        automaton.GetTransition(state, 0, transition);
                        if (label - 1 < transition.min)
                        {
                            if (runAutomaton.IsAccept(state))
                            {
                                output.SetLength(idx);
                                // if (DEBUG) System.out.println("  return " + output.utf8ToString());
                                return output.Get();
                            }

                            // pop
                            if (stack.Count() == 0)
                            {
                                // if (DEBUG) System.out.println("  pop ord=" + idx + " return null");
                                return null;
                            }
                            else
                            {
                                state = stack.RemoveLast();
                                idx--;
                                // if (DEBUG) System.out.println("  pop ord=" + (idx+1) + " label=" + (char) label +
                                // " first trans.min=" + (char) transitions[0].min);
                                label = input.bytes[input.offset + idx] & 0xff;
                            }
                        }
                        else
                        {
                            // if (DEBUG) System.out.println("  stop pop ord=" + idx + " first trans.min=" +
                            // (char) transitions[0].min);
                            break;
                        }
                    }
                }

                return AddTail(state, output, idx, label);
            }
            else
            {
                output.Grow(1 + idx);
                output.SetByteAt(idx, (byte)label);
                stack.Add(state);
                state = nextState;
                idx++;
            }
        }
    }

    /// <summary>
    /// Get a <see cref="ByteRunnable"/> instance, it will be different depending on whether a NFA or DFA is
    /// passed in, and does not guarantee returning non-null object
    /// </summary>
    public virtual ByteRunnable GetByteRunnable()
    {
        // they can be both null but not both non-null
        if (Asserts.Enabled && !(nfaRunAutomaton == null || runAutomaton == null))
            throw new InvalidOperationException("nfaRunAutomaton==null||runAutomaton==null");
        if (nfaRunAutomaton == null)
        {
            return runAutomaton;
        }

        return nfaRunAutomaton;
    }

    /// <summary>
    /// <para>
    /// Returns <c>true</c> if this <see cref="Lucene.Util.Automaton.CompiledAutomaton"/> internally holds the given <see cref="Automaton"/> instance. This is only the case on the <see cref="AUTOMATON_TYPE.NORMAL"/> paths built
    /// without a UTF-8 conversion (typically <c>isBinary=true</c> construction): the DFA path retains
    /// it as <c>Automaton</c>, and the NFA path retains it inside the internal NFA runner. Returns
    /// <c>false</c> for <see cref="AUTOMATON_TYPE.NONE"/>, <see cref="AUTOMATON_TYPE.ALL"/> and <see cref="AUTOMATON_TYPE.SINGLE"/> -- those short-circuit and keep no reference -- and for <c>isBinary=false</c> construction, where the internal automaton is a distinct UTF-8 conversion of
    /// the input.
    /// </para>
    /// <para>
    /// Useful for callers that keep their own reference to the same <see cref="Automaton"/> and want to
    /// avoid double-counting it in their own <c>Accountable.RamBytesUsed()</c> calculation.
    /// </para>
    /// </summary>
    public virtual bool SharesAutomaton(Automaton a)
    {
        return a == automaton || (nfaRunAutomaton != null && nfaRunAutomaton.GetAutomaton() == a);
    }

    /// <summary>
    /// Get a <see cref="TransitionAccessor"/> instance, it will be different depending on whether a NFA or
    /// DFA is passed in, and does not guarantee returning non-null object
    /// </summary>
    public virtual TransitionAccessor GetTransitionAccessor()
    {
        // they can be both null but not both non-null
        if (Asserts.Enabled && !(nfaRunAutomaton == null || automaton == null))
            throw new InvalidOperationException("nfaRunAutomaton==null||automaton==null");
        if (nfaRunAutomaton == null)
        {
            return automaton;
        }

        return nfaRunAutomaton;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + ((runAutomaton == null) ? 0 : runAutomaton.GetHashCode());
        result = prime * result + ((nfaRunAutomaton == null) ? 0 : nfaRunAutomaton.GetHashCode());
        result = prime * result + ((term == null) ? 0 : term.GetHashCode());
        result = prime * result + type.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        CompiledAutomaton other = (CompiledAutomaton)obj;
        if (type != other.type)
            return false;
        if (type == AUTOMATON_TYPE.SINGLE)
        {
            if (!term.Equals(other.term))
                return false;
        }
        else if (type == AUTOMATON_TYPE.NORMAL)
        {
            return Objects.Equals(runAutomaton, other.runAutomaton) && Objects.Equals(nfaRunAutomaton, other.nfaRunAutomaton);
        }

        return true;
    }

    public virtual long RamBytesUsed()
    {
        // this.automaton is accounted via runAutomaton.ramBytesUsed()
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(commonSuffixRef) + RamUsageEstimator.SizeOfObject(runAutomaton) + RamUsageEstimator.SizeOfObject(nfaRunAutomaton) + RamUsageEstimator.SizeOfObject(term) + RamUsageEstimator.SizeOfObject(transition);
    }
}
