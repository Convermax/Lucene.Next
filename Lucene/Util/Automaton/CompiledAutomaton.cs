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
public class CompiledAutomaton : IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(CompiledAutomaton));
    /// <summary>
    /// Automata are compiled into different internal forms for the most efficient execution depending
    /// upon the language they accept.
    /// </summary>
    public enum AutomatonType
    {
        /// <summary>
        /// Automaton that accepts no strings.
        /// </summary>
        None,
        /// <summary>
        /// Automaton that accepts all possible strings.
        /// </summary>
        All,
        /// <summary>
        /// Automaton that accepts only a single fixed string.
        /// </summary>
        Single,
        /// <summary>
        /// Catch-all for any other automata.
        /// </summary>
        Normal
    }

    /// <summary>
    /// If simplify is true this will be the "simplified" type; else, this is NORMAL
    /// </summary>
    public readonly AutomatonType Type;
    /// <summary>
    /// For <see cref="AutomatonType.Single"/> this is the singleton term.
    /// </summary>
    public readonly BytesRef Term;
    /// <summary>
    /// Matcher for quickly determining if a byte[] is accepted. only valid for <see cref="AutomatonType.Normal"/>.
    /// </summary>
    public readonly ByteRunAutomaton RunAutomaton;
    /// <summary>
    /// Two dimensional array of transitions, indexed by state number for traversal. The state
    /// numbering is consistent with <c>RunAutomaton</c>. Only valid for <see cref="AutomatonType.Normal"/>.
    /// </summary>
    public readonly Automaton Automaton;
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
    /// Shared common suffix accepted by the automaton. Only valid for <see cref="AutomatonType.Normal"/>,
    /// and only when the automaton accepts an infinite language. This will be null if the common
    /// prefix is length 0.
    /// </summary>
    public readonly BytesRef CommonSuffixRef;
    /// <summary>
    /// Indicates if the automaton accepts a finite set of strings. Only valid for <see cref="AutomatonType.Normal"/>.
    /// </summary>
    public readonly bool Finite;
    /// <summary>
    /// Which state, if any, accepts all suffixes, else -1.
    /// </summary>
    public readonly int SinkState;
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
        int numStates = automaton.NumStates;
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
                    if (t.Dest == s && t.Min == 0 && t.Max == 0xff)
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
    /// automaton is one the cases in <see cref="Lucene.Util.Automaton.CompiledAutomaton.AutomatonType"/>. Set finite to true if
    /// the automaton is finite, otherwise set to false if infinite or you don't know.
    /// </summary>
    public CompiledAutomaton(Automaton automaton, bool finite, bool simplify) : this(automaton, finite, simplify, false)
    {
    }

    /// <summary>
    /// Create this. If simplify is true, we run possibly expensive operations to determine if the
    /// automaton is one the cases in <see cref="Lucene.Util.Automaton.CompiledAutomaton.AutomatonType"/>. Set finite to true if
    /// the automaton is finite, otherwise set to false if infinite or you don't know.
    /// </summary>
    public CompiledAutomaton(Automaton automaton, bool finite, bool simplify, bool isBinary)
    {
        if (automaton.NumStates == 0)
        {
            automaton = new Automaton();
            automaton.CreateState();
        }

        // simplify requires a DFA
        if (simplify && automaton.IsDeterministic)
        {
            if (Operations.IsEmpty(automaton))
            {
                // matches nothing
                Type = AutomatonType.None;
                Term = null;
                CommonSuffixRef = null;
                RunAutomaton = null;
                this.Automaton = null;
                this.Finite = true;
                SinkState = -1;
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
                Type = AutomatonType.All;
                Term = null;
                CommonSuffixRef = null;
                RunAutomaton = null;
                this.Automaton = null;
                this.Finite = false;
                SinkState = -1;
                nfaRunAutomaton = null;
                return;
            }

            IntsRef singleton = Operations.GetSingleton(automaton);
            if (singleton != null)
            {
                // matches a fixed string
                Type = AutomatonType.Single;
                CommonSuffixRef = null;
                RunAutomaton = null;
                this.Automaton = null;
                this.Finite = true;
                if (isBinary)
                {
                    Term = StringHelper.IntsRefToBytesRef(singleton);
                }
                else
                {
                    Term = new BytesRef(UnicodeUtil.NewString(singleton.Ints, singleton.Offset, singleton.Length));
                }

                SinkState = -1;
                nfaRunAutomaton = null;
                return;
            }
        }

        Type = AutomatonType.Normal;
        Term = null;
        this.Finite = finite;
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
        if (this.Finite || automaton.NumStates + automaton.NumTransitions > 1000)
        {
            CommonSuffixRef = null;
        }
        else
        {
            BytesRef suffix = Operations.GetCommonSuffixBytesRef(binary);
            if (suffix.Length == 0)
            {
                CommonSuffixRef = null;
            }
            else
            {
                CommonSuffixRef = suffix;
            }
        }

        if (automaton.IsDeterministic == false && binary.IsDeterministic == false)
        {
            this.Automaton = null;
            this.RunAutomaton = null;
            this.SinkState = -1;
            this.nfaRunAutomaton = new NFARunAutomaton(binary, 0x100);
        }
        else
        {
            // We already had a DFA (or threw exception), according to mike UTF32toUTF8 won't "blow up"
            binary = Operations.Determinize(binary, int.MaxValue);
            RunAutomaton = new ByteRunAutomaton(binary, true, isBinary);
            this.Automaton = RunAutomaton.automaton;
            // TODO: this is a bit fragile because if the automaton is not minimized there could be more
            // than 1 sink state but auto-prefix will fail
            // to run for those:
            SinkState = FindSinkState(this.Automaton);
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
        int numTransitions = Automaton.InitTransition(state, transition);
        for (int i = 0; i < numTransitions; i++)
        {
            Automaton.GetNextTransition(transition);
            if (transition.Min < leadLabel)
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
        Automaton.GetTransition(state, maxIndex, transition);
        // Append floorLabel
        int floorLabel;
        if (transition.Max > leadLabel - 1)
        {
            floorLabel = leadLabel - 1;
        }
        else
        {
            floorLabel = transition.Max;
        }

        // System.out.println("  floorLabel=" + (char) floorLabel);
        term.Grow(1 + idx);
        // if (DEBUG) System.out.println("  add floorLabel=" + (char) floorLabel + " idx=" + idx);
        term.SetByteAt(idx, (byte)floorLabel);
        state = transition.Dest;
        // System.out.println("  dest: " + state);
        idx++;
        // Push down to last accept state
        while (true)
        {
            numTransitions = Automaton.GetNumTransitions(state);
            if (numTransitions == 0)
            {
                // System.out.println("state=" + state + " 0 trans");
                if (Asserts.Enabled && !RunAutomaton.IsAccept(state))
                    throw new InvalidOperationException("runAutomaton.IsAccept(state)");
                term.Length = idx;
                // if (DEBUG) System.out.println("  return " + term.utf8ToString());
                return term.Get();
            }
            else
            {
                // We are pushing "top" -- so get last label of
                // last transition:
                // System.out.println("get state=" + state + " numTrans=" + numTransitions);
                Automaton.GetTransition(state, numTransitions - 1, transition);
                term.Grow(1 + idx);
                // if (DEBUG) System.out.println("  push maxLabel=" + (char) lastTransition.max + " idx=" +
                // idx);
                // System.out.println("  add trans dest=" + scratch.dest + " label=" + (char) scratch.max);
                term.SetByteAt(idx, (byte)transition.Max);
                state = transition.Dest;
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
        switch (Type)
        {
            case AutomatonType.None:
                return TermsEnum.Empty;
            case AutomatonType.All:
                return terms.GetIterator();
            case AutomatonType.Single:
                return new SingleTermsEnum(terms.GetIterator(), Term);
            case AutomatonType.Normal:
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
            switch (Type)
            {
                case AutomatonType.Normal:
                    visitor.ConsumeTermsMatching(parent, field, () => this.ByteRunnable);
                    break;
                case AutomatonType.None:
                    break;
                case AutomatonType.All:
                    visitor.ConsumeTermsMatching(parent, field, () => new ByteRunAutomaton(Automata.MakeAnyString()));
                    break;
                case AutomatonType.Single:
                    visitor.ConsumeTerms(parent, new Term(field, Term));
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
        if (input.Length == 0)
        {
            if (RunAutomaton.IsAccept(state))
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
            int label = input.Bytes[input.Offset + idx] & 0xff;
            int nextState = RunAutomaton.Step(state, label);
            if (idx == input.Length - 1)
            {
                if (nextState != -1 && RunAutomaton.IsAccept(nextState))
                {
                    // Input string is accepted
                    output.Grow(1 + idx);
                    output.SetByteAt(idx, (byte)label);
                    output.Length = input.Length;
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
                    int numTransitions = Automaton.GetNumTransitions(state);
                    if (numTransitions == 0)
                    {
                        if (Asserts.Enabled && !RunAutomaton.IsAccept(state))
                            throw new InvalidOperationException("runAutomaton.IsAccept(state)");
                        output.Length = idx;
                        // if (DEBUG) System.out.println("  return " + output.utf8ToString());
                        return output.Get();
                    }
                    else
                    {
                        Automaton.GetTransition(state, 0, transition);
                        if (label - 1 < transition.Min)
                        {
                            if (RunAutomaton.IsAccept(state))
                            {
                                output.Length = idx;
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
                                label = input.Bytes[input.Offset + idx] & 0xff;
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
    /// Get a <see cref="IByteRunnable"/> instance, it will be different depending on whether a NFA or DFA is
    /// passed in, and does not guarantee returning non-null object
    /// </summary>
    public virtual IByteRunnable ByteRunnable
    {
        get
        {
            // they can be both null but not both non-null
            if (Asserts.Enabled && !(nfaRunAutomaton == null || RunAutomaton == null))
                throw new InvalidOperationException("nfaRunAutomaton==null||runAutomaton==null");
            if (nfaRunAutomaton == null)
            {
                return RunAutomaton;
            }

            return nfaRunAutomaton;
        }
    }

    /// <summary>
    /// <para>
    /// Returns <c>true</c> if this <see cref="Lucene.Util.Automaton.CompiledAutomaton"/> internally holds the given <see cref="Automaton"/> instance. This is only the case on the <see cref="AutomatonType.Normal"/> paths built
    /// without a UTF-8 conversion (typically <c>isBinary=true</c> construction): the DFA path retains
    /// it as <c>Automaton</c>, and the NFA path retains it inside the internal NFA runner. Returns
    /// <c>false</c> for <see cref="AutomatonType.None"/>, <see cref="AutomatonType.All"/> and <see cref="AutomatonType.Single"/> -- those short-circuit and keep no reference -- and for <c>isBinary=false</c> construction, where the internal automaton is a distinct UTF-8 conversion of
    /// the input.
    /// </para>
    /// <para>
    /// Useful for callers that keep their own reference to the same <see cref="Automaton"/> and want to
    /// avoid double-counting it in their own <c>Accountable.RamBytesUsed</c> calculation.
    /// </para>
    /// </summary>
    public virtual bool SharesAutomaton(Automaton a)
    {
        return a == Automaton || (nfaRunAutomaton != null && nfaRunAutomaton.Automaton == a);
    }

    /// <summary>
    /// Get a <see cref="ITransitionAccessor"/> instance, it will be different depending on whether a NFA or
    /// DFA is passed in, and does not guarantee returning non-null object
    /// </summary>
    public virtual ITransitionAccessor TransitionAccessor
    {
        get
        {
            // they can be both null but not both non-null
            if (Asserts.Enabled && !(nfaRunAutomaton == null || Automaton == null))
                throw new InvalidOperationException("nfaRunAutomaton==null||automaton==null");
            if (nfaRunAutomaton == null)
            {
                return Automaton;
            }

            return nfaRunAutomaton;
        }
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + ((RunAutomaton == null) ? 0 : RunAutomaton.GetHashCode());
        result = prime * result + ((nfaRunAutomaton == null) ? 0 : nfaRunAutomaton.GetHashCode());
        result = prime * result + ((Term == null) ? 0 : Term.GetHashCode());
        result = prime * result + Type.GetHashCode();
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
        if (Type != other.Type)
            return false;
        if (Type == AutomatonType.Single)
        {
            if (!Term.Equals(other.Term))
                return false;
        }
        else if (Type == AutomatonType.Normal)
        {
            return Objects.Equals(RunAutomaton, other.RunAutomaton) && Objects.Equals(nfaRunAutomaton, other.nfaRunAutomaton);
        }

        return true;
    }

    public virtual long RamBytesUsed
    {
        get
        {
            // this.automaton is accounted via runAutomaton.RamBytesUsed
            return BaseRamBytes + RamUsageEstimator.SizeOfObject(CommonSuffixRef) + RamUsageEstimator.SizeOfObject(RunAutomaton) + RamUsageEstimator.SizeOfObject(nfaRunAutomaton) + RamUsageEstimator.SizeOfObject(Term) + RamUsageEstimator.SizeOfObject(transition);
        }
    }
}
