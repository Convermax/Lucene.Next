using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// The "intersect" <see cref="TermsEnum"/> response to <see cref="UniformSplitTerms.Intersect(CompiledAutomaton, BytesRef)"/>, intersecting the terms with an
/// automaton.
/// </para>
/// <para>
/// By design of the UniformSplit block keys, it is less efficient than <c>org.apache.lucene.backward_codecs.lucene40.blocktree.IntersectTermsEnum</c> for <c>Lucene.Search.FuzzyQuery</c> (-37%). It is slightly slower for <c>Lucene.Search.WildcardQuery</c> (-5%) and slightly faster for <c>Lucene.Search.PrefixQuery</c> (+5%).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IntersectBlockReader : BlockReader
{
    /// <summary>
    /// Block iteration order. Whether to move next block, jump to a block away, or end the iteration.
    /// </summary>
    protected enum BlockIteration
    {
        Next,
        Seek,
        End
    }

    /// <summary>
    /// <para>
    /// Threshold that controls when to attempt to jump to a block away.
    /// </para>
    /// <para>
    /// This counter is 0 when entering a block. It is incremented each time a term is rejected by
    /// the automaton. When the counter is greater than or equal to this threshold, then we compute the
    /// next term accepted by the automaton, with <see cref="AutomatonNextTermCalculator"/>, and we jump to a
    /// block away if the next term accepted is greater than the immediate next term in the block.
    /// </para>
    /// <para>
    /// A low value, for example 1, improves the performance of automatons requiring many jumps, for
    /// example <c>lucene.search.FuzzyQuery</c> and most <c>lucene.search.WildcardQuery</c>. A higher value improves the performance of automatons
    /// with less or no jump, for example <c>lucene.search.PrefixQuery</c>. A threshold of
    /// 4 seems to be a good balance.
    /// </para>
    /// </summary>
    protected readonly int NumConsecutivelyRejectedTermsThreshold = 4;
    protected readonly ITransitionAccessor transitionAccessor;
    protected readonly IByteRunnable byteRunnable;
    protected readonly bool finite;
    // maybe null
    protected readonly BytesRef commonSuffix;
    protected readonly int minTermLength;
    protected readonly AutomatonNextTermCalculator nextStringCalculator;
    /// <summary>
    /// Set this when our current mode is seeking to this term. Set to null after.
    /// </summary>
    protected BytesRef seekTerm;
    /// <summary>
    /// Number of bytes accepted by the automaton when validating the current term.
    /// </summary>
    protected int numMatchedBytes;
    /// <summary>
    /// Automaton states reached when validating the current term, from 0 to <c>NumMatchedBytes</c> -
    /// 1.
    /// </summary>
    protected int[] states;
    /// <summary>
    /// Block iteration order determined when scanning the terms in the current block.
    /// </summary>
    protected BlockIteration blockIteration;
    /// <summary>
    /// Counter of the number of consecutively rejected terms. Depending on <see cref="NumConsecutivelyRejectedTermsThreshold"/>, this may trigger a jump to a block away.
    /// </summary>
    protected int numConsecutivelyRejectedTerms;
    protected internal IntersectBlockReader(CompiledAutomaton compiled, BytesRef startTerm, IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder) : base(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder)
    {
        this.byteRunnable = compiled.ByteRunnable;
        this.transitionAccessor = compiled.TransitionAccessor;
        finite = compiled.Finite;
        commonSuffix = compiled.CommonSuffixRef;
        minTermLength = MinTermLength;
        nextStringCalculator = new AutomatonNextTermCalculator(this, compiled);
        seekTerm = startTerm;
    }

    /// <summary>
    /// Computes the minimal length of the terms accepted by the automaton. This speeds up the term
    /// scanning for automatons accepting a finite language.
    /// </summary>
    protected virtual int MinTermLength
    {
        get
        {
            // Automatons accepting infinite language (e.g. PrefixQuery and WildcardQuery) do not benefit
            // much from
            // min term length while it takes time to compute it. More precisely, by skipping this
            // computation PrefixQuery
            // is significantly boosted while WildcardQuery might be slightly degraded on average. This min
            // term length
            // mainly boosts FuzzyQuery.
            int commonSuffixLength = commonSuffix == null ? 0 : commonSuffix.Length;
            if (!finite)
            {
                return commonSuffixLength;
            }

            // Since we are only dealing with finite language, there is no loop to detect.
            int commonPrefixLength = 0;
            int state = 0;
            Transition t = null;
            while (true)
            {
                if (byteRunnable.IsAccept(state))
                {
                    // The common prefix reaches a final state. So common prefix and common suffix overlap.
                    // Min term length is the max between common prefix and common suffix lengths.
                    return Math.Max(commonPrefixLength, commonSuffixLength);
                }

                if (transitionAccessor.GetNumTransitions(state) == 1)
                {
                    if (t == null)
                    {
                        t = new Transition();
                    }

                    transitionAccessor.GetTransition(state, 0, t);
                    if (t.Min == t.Max)
                    {
                        state = t.Dest;
                        commonPrefixLength++;
                        continue;
                    }
                }

                break;
            }

            // Min term length is the sum of common prefix and common suffix lengths.
            return commonPrefixLength + commonSuffixLength;
        }
    }

    public override BytesRef Next()
    {
        if (blockHeader == null)
        {
            if (!SeekFirstBlock())
            {
                return null;
            }

            states = new int[32];
            blockIteration = BlockIteration.Next;
        }

        termState = null;
        do
        {
            BytesRef term = NextTermInBlockMatching();
            if (term != null)
            {
                return term;
            }
        }
        while (NextBlock());
        return null;
    }

    protected virtual bool SeekFirstBlock()
    {
        seekTerm = nextStringCalculator.NextSeekTerm(seekTerm);
        if (seekTerm == null)
        {
            return false;
        }

        long blockStartFP = GetOrCreateDictionaryBrowser().SeekBlock(seekTerm);
        if (blockStartFP == -1)
        {
            blockStartFP = fieldMetadata.FirstBlockStartFP;
        }
        else if (IsBeyondLastTerm(seekTerm, blockStartFP))
        {
            return false;
        }

        InitializeHeader(seekTerm, blockStartFP);
        return blockHeader != null;
    }

    /// <summary>
    /// Finds the next block line that matches (accepted by the automaton), or null when at end of
    /// block.
    /// </summary>
    /// <returns>The next term in the current block that is accepted by the automaton; or null if none.</returns>
    protected virtual BytesRef NextTermInBlockMatching()
    {
        if (seekTerm == null)
        {
            if (ReadLineInBlock() == null)
            {
                return null;
            }
        }
        else
        {
            TermsEnum.SeekStatus seekStatus = SeekInBlock(seekTerm);
            seekTerm = null;
            if (seekStatus == SeekStatus.End)
            {
                return null;
            }

            if (Asserts.Enabled && !(numMatchedBytes == 0))
                throw new InvalidOperationException("numMatchedBytes==0");
            if (Asserts.Enabled && !(numConsecutivelyRejectedTerms == 0))
                throw new InvalidOperationException("numConsecutivelyRejectedTerms==0");
        }

        while (true)
        {
            TermBytes lineTermBytes = blockLine.TermBytes;
            BytesRef lineTerm = lineTermBytes.Term;
            if (Asserts.Enabled && !(lineTerm.Offset == 0))
                throw new InvalidOperationException("lineTerm.offset==0");
            if (states.Length <= lineTerm.Length)
            {
                states = ArrayUtil.GrowExact(states, ArrayUtil.Oversize(lineTerm.Length + 1, sizeof(byte)));
            }

            // Since terms are delta encoded, we may start the automaton steps from the last state reached
            // by the previous term.
            int index = Math.Min(lineTermBytes.SuffixOffset, numMatchedBytes);
            // Skip this term early if it is shorter than the min term length, or if it does not end with
            // the common suffix
            // accepted by the automaton.
            if (lineTerm.Length >= minTermLength && (commonSuffix == null || EndsWithCommonSuffix(lineTerm.Bytes, lineTerm.Length)))
            {
                int state = states[index];
                while (true)
                {
                    if (index == lineTerm.Length)
                    {
                        if (byteRunnable.IsAccept(state))
                        {
                            // The automaton accepts the current term. Record the number of matched bytes and
                            // return the term.
                            if (Asserts.Enabled && !byteRunnable.Run(lineTerm.Bytes, 0, lineTerm.Length))
                                throw new InvalidOperationException("byteRunnable.Run(lineTerm.bytes,0,lineTerm.length)");
                            numMatchedBytes = index;
                            if (numConsecutivelyRejectedTerms > 0)
                            {
                                numConsecutivelyRejectedTerms = 0;
                            }

                            if (Asserts.Enabled && !(blockIteration == BlockIteration.Next))
                                throw new InvalidOperationException("blockIteration==BlockIteration.NEXT");
                            return lineTerm;
                        }

                        break;
                    }

                    state = byteRunnable.Step(state, lineTerm.Bytes[index] & 0xff);
                    if (state == -1)
                    {
                        // The automaton rejects the current term.
                        break;
                    }

                    // Record the reached automaton state.
                    states[++index] = state;
                }
            }

            // The current term is not accepted by the automaton.
            // Still record the reached automaton state to start the next term steps from there.
            if (Asserts.Enabled && !(!byteRunnable.Run(lineTerm.Bytes, 0, lineTerm.Length)))
                throw new InvalidOperationException("!byteRunnable.Run(lineTerm.bytes,0,lineTerm.length)");
            numMatchedBytes = index;
            // If the number of consecutively rejected terms reaches the threshold,
            // then determine whether it is worthwhile to jump to a block away.
            if (++numConsecutivelyRejectedTerms >= NumConsecutivelyRejectedTermsThreshold && lineIndexInBlock < blockHeader.LinesCount - 1 && !nextStringCalculator.IsLinearState(lineTerm))
            {
                // Compute the next term accepted by the automaton after the current term.
                if ((seekTerm = nextStringCalculator.NextSeekTerm(lineTerm)) == null)
                {
                    blockIteration = BlockIteration.End;
                    return null;
                }

                // It is worthwhile to jump to a block away if the next term accepted is after the next term
                // in the block.
                // Actually the block away may be the current block, but this is a good heuristic.
                ReadLineInBlock();
                if (seekTerm.CompareTo(blockLine.TermBytes.Term) > 0)
                {
                    // Stop scanning this block terms and set the iteration order to jump to a block away by
                    // seeking seekTerm.
                    blockIteration = BlockIteration.Seek;
                    return null;
                }

                seekTerm = null;
                // If it is not worthwhile to jump to a block away, do not attempt anymore for the current
                // block.
                numConsecutivelyRejectedTerms = int.MinValue;
            }
            else if (ReadLineInBlock() == null)
            {
                // No more terms in the block. The iteration order is to open the very next block.
                if (Asserts.Enabled && !(blockIteration == BlockIteration.Next))
                    throw new InvalidOperationException("blockIteration==BlockIteration.NEXT");
                return null;
            }
        }
    }

    /// <summary>
    /// Indicates whether the given term ends with the automaton common suffix. This allows to quickly
    /// skip terms that the automaton would reject eventually.
    /// </summary>
    protected virtual bool EndsWithCommonSuffix(byte[] termBytes, int termLength)
    {
        byte[] suffixBytes = commonSuffix.Bytes;
        int suffixLength = commonSuffix.Length;
        int offset = termLength - suffixLength;
        // We already checked minTermLength.
        if (Asserts.Enabled && !(offset >= 0))
            throw new InvalidOperationException("offset>=0");
        for (int i = 0; i < suffixLength; i++)
        {
            if (termBytes[offset + i] != suffixBytes[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Opens the next block. Depending on the <see cref="BlockIteration"/> order, it may be the very next
    /// block, or a block away that may contain <c>SeekTerm</c>.
    /// </summary>
    /// <returns>true if the next block is opened; false if there is no blocks anymore and the iteration
    ///     is over.</returns>
    protected virtual bool NextBlock()
    {
        long blockStartFP;
        switch (blockIteration)
        {
            case BlockIteration.Next:
                if (Asserts.Enabled && !(seekTerm == null))
                    throw new InvalidOperationException("seekTerm==null");
                blockStartFP = blockInput.FilePointer;
                break;
            case BlockIteration.Seek:
                if (Asserts.Enabled && !(seekTerm != null))
                    throw new InvalidOperationException("seekTerm!=null");
                blockStartFP = GetOrCreateDictionaryBrowser().SeekBlock(seekTerm);
                if (IsBeyondLastTerm(seekTerm, blockStartFP))
                {
                    return false;
                }

                blockIteration = BlockIteration.Next;
                break;
            case BlockIteration.End:
                return false;
            default:
                throw new NotSupportedException("Unsupported " + typeof(BlockIteration).GetSimpleName());
        }

        numMatchedBytes = 0;
        numConsecutivelyRejectedTerms = 0;
        InitializeHeader(seekTerm, blockStartFP);
        return blockHeader != null;
    }

    public override bool SeekExact(BytesRef text)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        throw new NotSupportedException();
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// This is mostly a copy of AutomatonTermsEnum. Since it's an inner class, the outer class can
    /// call methods that ATE does not expose. It'd be nice if ATE's logic could be more extensible.
    /// </summary>
    protected class AutomatonNextTermCalculator
    {
        // for path tracking: each short records gen when we last
        // visited the state; we use gens to avoid having to clear
        protected short[] visited;
        protected short curGen;
        // the reference used for seeking forwards through the term dictionary
        protected readonly BytesRefBuilder seekBytesRef = new BytesRefBuilder();
        // true if we are enumerating an infinite portion of the DFA.
        // in this case it is faster to drive the query based on the terms dictionary.
        // when this is true, linearUpperBound indicate the end of range
        // of terms where we should simply do sequential reads instead.
        protected bool linear;
        protected readonly BytesRef linearUpperBound = new BytesRef();
        protected readonly Transition transition = new Transition();
        protected readonly IntsRefBuilder savedStates = new IntsRefBuilder();
        internal AutomatonNextTermCalculator(IntersectBlockReader pclass, CompiledAutomaton compiled)
        {
            this.pclass = pclass;
            visited = compiled.Finite ? null : new short[this.pclass.byteRunnable.Size];
        }

        /// <summary>
        /// Records the given state has been visited.
        /// </summary>
        private void SetVisited(int state)
        {
            if (this.pclass.finite == false)
            {
                if (state >= visited.Length)
                {
                    visited = ArrayUtil.Grow(visited, state + 1);
                }

                visited[state] = curGen;
            }
        }

        /// <summary>
        /// Indicates whether the given state has been visited.
        /// </summary>
        private bool IsVisited(int state)
        {
            return !this.pclass.finite && state < visited.Length && visited[state] == curGen;
        }

        /// <summary>
        /// True if the current state of the automata is best iterated linearly (without seeking).
        /// </summary>
        internal virtual bool IsLinearState(BytesRef term)
        {
            return linear && term.CompareTo(linearUpperBound) < 0;
        }

        /// <summary>
        /// </summary>
        /// <remarks>@seelucene.index.FilteredTermsEnum#nextSeekTerm(BytesRef)</remarks>
        internal virtual BytesRef NextSeekTerm(BytesRef term)
        {
            // System.out.println("ATE.nextSeekTerm term=" + term);
            if (term == null)
            {
                if (Asserts.Enabled && !(seekBytesRef.Length == 0))
                    throw new InvalidOperationException("seekBytesRef.Length()==0");
                // return the empty term, as it's valid
                if (this.pclass.byteRunnable.IsAccept(0))
                {
                    return seekBytesRef.Get();
                }
            }
            else
            {
                seekBytesRef.CopyBytes(term);
            }

            // seek to the next possible string;
            if (NextString())
            {
                // reposition
                return seekBytesRef.Get();
            }
            else
            {
                // no more possible strings can match
                return null;
            }
        }

        /// <summary>
        /// Sets the enum to operate in linear fashion, as we have found a looping transition at
        /// position: we set an upper bound and act like a TermRangeQuery for this portion of the term
        /// space.
        /// </summary>
        protected virtual void SetLinear(int position)
        {
            if (Asserts.Enabled && !(linear == false))
                throw new InvalidOperationException("linear==false");
            int state = 0;
            int maxInterval = 0xff;
            // System.out.println("setLinear pos=" + position + " seekbytesRef=" + seekBytesRef);
            for (int i = 0; i < position; i++)
            {
                state = this.pclass.byteRunnable.Step(state, seekBytesRef.ByteAt(i) & 0xff);
                if (Asserts.Enabled && !(state >= 0))
                    throw new InvalidOperationException("state=" + state);
            }

            int numTransitions = this.pclass.transitionAccessor.GetNumTransitions(state);
            this.pclass.transitionAccessor.InitTransition(state, transition);
            for (int i = 0; i < numTransitions; i++)
            {
                this.pclass.transitionAccessor.GetNextTransition(transition);
                if (transition.Min <= (seekBytesRef.ByteAt(position) & 0xff) && (seekBytesRef.ByteAt(position) & 0xff) <= transition.Max)
                {
                    maxInterval = transition.Max;
                    break;
                }
            }

            // 0xff terms don't get the optimization... not worth the trouble.
            if (maxInterval != 0xff)
                maxInterval++;
            int length = position + 1;
            /* position + maxTransition */
            if (linearUpperBound.Bytes.Length < length)
            {
                linearUpperBound.Bytes = new byte[ArrayUtil.Oversize(length, sizeof(byte))];
            }

            Array.Copy(seekBytesRef.Bytes, 0, linearUpperBound.Bytes, 0, position);
            linearUpperBound.Bytes[position] = (byte)maxInterval;
            linearUpperBound.Length = length;
            linear = true;
        }

        /// <summary>
        /// <para>
        /// Increments the byte buffer to the next String in binary order after s that will not put the
        /// machine into a reject state. If such a string does not exist, returns false.
        /// </para>
        /// <para>
        /// The correctness of this method depends upon the automaton being deterministic, and having
        /// no transitions to dead states.
        /// </para>
        /// </summary>
        /// <returns>true if more possible solutions exist for the DFA</returns>
        protected virtual bool NextString()
        {
            int state;
            int pos = 0;
            savedStates.Grow(seekBytesRef.Length + 1);
            savedStates.SetIntAt(0, 0);
            while (true)
            {
                if (!this.pclass.finite && ++curGen == 0)
                {
                    // Clear the visited states every time curGen wraps (so very infrequently to not impact
                    // average perf).
                    Arrays.Fill(visited, (short)-1);
                }

                linear = false;
                // walk the automaton until a character is rejected.
                for (state = savedStates.IntAt(pos); pos < seekBytesRef.Length; pos++)
                {
                    SetVisited(state);
                    int nextState = this.pclass.byteRunnable.Step(state, seekBytesRef.ByteAt(pos) & 0xff);
                    if (nextState == -1)
                        break;
                    savedStates.SetIntAt(pos + 1, nextState);
                    // we found a loop, record it for faster enumeration
                    if (!linear && IsVisited(nextState))
                    {
                        SetLinear(pos);
                    }

                    state = nextState;
                }

                // take the useful portion, and the last non-reject state, and attempt to
                // append characters that will match.
                if (NextString(state, pos))
                {
                    return true;
                }
                else
                {
                    /* no more solutions exist from this useful portion, backtrack */
                    if ((pos = Backtrack(pos)) < 0)
                        /* no more solutions at all */
                        return false;
                    int newState = this.pclass.byteRunnable.Step(savedStates.IntAt(pos), seekBytesRef.ByteAt(pos) & 0xff);
                    if (newState >= 0 && this.pclass.byteRunnable.IsAccept(newState))
                        /* String is good to go as-is */
                        return true;
                    /* else advance further */
                    // paranoia? if we backtrack thru an infinite DFA, the loop detection is important!
                    // for now, restart from scratch for all infinite DFAs
                    if (!this.pclass.finite)
                        pos = 0;
                }
            }
        }

        /// <summary>
        /// <para>
        /// Returns the next String in lexicographic order that will not put the machine into a reject
        /// state.
        /// </para>
        /// <para>
        /// This method traverses the DFA from the given position in the String, starting at the given
        /// state.
        /// </para>
        /// <para>
        /// If this cannot satisfy the machine, returns false. This method will walk the minimal path,
        /// in lexicographic order, as long as possible.
        /// </para>
        /// <para>
        /// If this method returns false, then there might still be more solutions, it is necessary to
        /// backtrack to find out.
        /// </para>
        /// </summary>
        /// <param name="state">current non-reject state</param>
        /// <param name="position">useful portion of the string</param>
        /// <returns>true if more possible solutions exist for the DFA from this position</returns>
        protected virtual bool NextString(int state, int position)
        {
            /*
             * the next lexicographic character must be greater than the existing
             * character, if it exists.
             */
            int c = 0;
            if (position < seekBytesRef.Length)
            {
                c = seekBytesRef.ByteAt(position) & 0xff;
                // if the next byte is 0xff and is not part of the useful portion,
                // then by definition it puts us in a reject state, and therefore this
                // path is dead. there cannot be any higher transitions. backtrack.
                if (c++ == 0xff)
                    return false;
            }

            seekBytesRef.Length = position;
            SetVisited(state);
            int numTransitions = this.pclass.transitionAccessor.GetNumTransitions(state);
            this.pclass.transitionAccessor.InitTransition(state, transition);
            for (int i = 0; i < numTransitions; i++)
            {
                this.pclass.transitionAccessor.GetNextTransition(transition);
                if (transition.Max >= c)
                {
                    int nextChar = Math.Max(c, transition.Min);
                    // append either the next sequential char, or the minimum transition
                    seekBytesRef.Append((byte)nextChar);
                    state = transition.Dest;
                    /*
                     * as long as is possible, continue down the minimal path in
                     * lexicographic order. if a loop or accept state is encountered, stop.
                     */
                    while (!IsVisited(state) && !this.pclass.byteRunnable.IsAccept(state))
                    {
                        SetVisited(state);
                        this.pclass./*
                         * Note: we work with a DFA with no transitions to dead states.
                         * so the below is ok, if it is not an accept state,
                         * then there MUST be at least one transition.
                         */
                        transitionAccessor.InitTransition(state, transition);
                        this.pclass.transitionAccessor.GetNextTransition(transition);
                        state = transition.Dest;
                        // append the minimum transition
                        seekBytesRef.Append((byte)transition.Min);
                        // we found a loop, record it for faster enumeration
                        if (!linear && IsVisited(state))
                        {
                            SetLinear(seekBytesRef.Length - 1);
                        }
                    }

                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Attempts to backtrack thru the string after encountering a dead end at some given position.
        /// Returns false if no more possible strings can match.
        /// </summary>
        /// <param name="position">current position in the input String</param>
        /// <returns><c>position &gt;= 0</c> if more possible solutions exist for the DFA</returns>
        protected virtual int Backtrack(int position)
        {
            while (position-- > 0)
            {
                int nextChar = seekBytesRef.ByteAt(position) & 0xff;
                // if a character is 0xff it's a dead-end too,
                // because there is no higher character in binary sort order.
                if (nextChar++ != 0xff)
                {
                    seekBytesRef.SetByteAt(position, (byte)nextChar);
                    seekBytesRef.Length = position + 1;
                    return position;
                }
            }

            return -1; /* all solutions exhausted */
        }

        private readonly IntersectBlockReader pclass;
    }
}
