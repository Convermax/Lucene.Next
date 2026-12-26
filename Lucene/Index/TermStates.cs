using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Maintains a <see cref="IndexReader"/> <see cref="TermState"/> view over <see cref="IndexReader"/> instances
/// containing a single term. The <see cref="TermStates"/> doesn't track if the given <see cref="TermState"/>
/// objects are valid, neither if the <see cref="TermState"/> instances refer to the same terms in the
/// associated readers.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class TermStates
{
    private static readonly TermState EmptyTermstate = new AnonymousTermState();
    private sealed class AnonymousTermState : TermState
    {
        public override void CopyFrom(TermState other)
        {
        }
    }

    // Important: do NOT keep hard references to index readers
    private readonly object topReaderContextIdentity;
    private readonly TermState[] states;
    // null if stats are to be used
    private readonly Term term;
    private int docFreq;
    private long totalTermFreq;
    private TermStates(Term term, IndexReaderContext context)
    {
        if (Asserts.Enabled && !(context != null && context.IsTopLevel))
            throw new InvalidOperationException("context!=null&&context.isTopLevel");
        topReaderContextIdentity = context.identity;
        docFreq = 0;
        totalTermFreq = 0;
        states = new TermState[context.Leaves.Count];
        this.term = term;
    }

    /// <summary>
    /// Creates an empty <see cref="Lucene.Index.TermStates"/> from a <see cref="IndexReaderContext"/>
    /// </summary>
    public TermStates(IndexReaderContext context) : this(null, context)
    {
    }

    /// <summary>
    /// Expert: Return whether this <see cref="Lucene.Index.TermStates"/> was built for the given <see cref="IndexReaderContext"/>. This is typically used for assertions.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public bool WasBuiltFor(IndexReaderContext context)
    {
        return topReaderContextIdentity == context.identity;
    }

    /// <summary>
    /// Creates a <see cref="Lucene.Index.TermStates"/> with an initial <see cref="TermState"/>, <see cref="IndexReader"/> pair.
    /// </summary>
    public TermStates(IndexReaderContext context, TermState state, int ord, int docFreq, long totalTermFreq) : this(null, context)
    {
        Register(state, ord, docFreq, totalTermFreq);
    }

    private record PendingTermLookup(TermsEnum TermsEnum, IOBooleanSupplier Supplier)
    {
    }

    /// <summary>
    /// <para>
    /// Creates a <see cref="Lucene.Index.TermStates"/> from a top-level <see cref="IndexReaderContext"/> and the given <see cref="Term"/>. This method will lookup the given term in all context's leaf readers and register each
    /// of the readers containing the term in the returned <see cref="Lucene.Index.TermStates"/> using the leaf reader's
    /// ordinal.
    /// </para>
    /// <para>
    /// Note: the given context must be a top-level context.
    /// </para>
    /// </summary>
    /// <param name="needsStats">if <c>true</c> then all leaf contexts will be visited up-front to collect
    ///     term statistics. Otherwise, the <see cref="TermState"/> objects will be built only when requested</param>
    public static TermStates Build(IndexSearcher indexSearcher, Term term, bool needsStats)
    {
        IndexReaderContext context = indexSearcher.TopReaderContext;
        if (Asserts.Enabled && !(context != null))
            throw new InvalidOperationException("context!=null");
        TermStates perReaderTermState = new TermStates(needsStats ? null : term, context);
        if (needsStats && context.Leaves.Count == 1)
        {
            // There is no other segment to look into while this one is being read
            Terms terms = context.Leaves[0].Reader.GetTerms(term.Field);
            TermsEnum termsEnum = terms?.GetIterator();
            if (termsEnum != null && termsEnum.SeekExact(term.Bytes))
            {
                perReaderTermState.Register(termsEnum.GetTermState(), 0, termsEnum.DocFreq, termsEnum.TotalTermFreq);
            }
        }
        else if (needsStats)
        {
            PendingTermLookup[] pendingTermLookups = new PendingTermLookup[0];
            foreach (LeafReaderContext ctx in context.Leaves)
            {
                Terms terms = ctx.Reader.GetTerms(term.Field);
                if (terms == null)
                {
                    continue;
                }

                TermsEnum termsEnum = terms.GetIterator();
                // Schedule the I/O in the terms dictionary in the background.
                IOBooleanSupplier termExistsSupplier = termsEnum.PrepareSeekExact(term.Bytes);
                if (termExistsSupplier != null)
                {
                    pendingTermLookups = ArrayUtil.Grow(pendingTermLookups, ctx.Ord + 1);
                    pendingTermLookups[ctx.Ord] = new PendingTermLookup(termsEnum, termExistsSupplier);
                }
            }

            for (int ord = 0; ord < pendingTermLookups.Length; ++ord)
            {
                PendingTermLookup pendingTermLookup = pendingTermLookups[ord];
                if (pendingTermLookup != null && pendingTermLookup.Supplier.Get())
                {
                    TermsEnum termsEnum = pendingTermLookup.TermsEnum;
                    perReaderTermState.Register(termsEnum.GetTermState(), ord, termsEnum.DocFreq, termsEnum.TotalTermFreq);
                }
            }
        }

        return perReaderTermState;
    }

    /// <summary>
    /// Clears the <see cref="Lucene.Index.TermStates"/> internal state and removes all registered <see cref="TermState"/>s
    /// </summary>
    public void Clear()
    {
        docFreq = 0;
        totalTermFreq = 0;
        Arrays.Fill(states, null);
    }

    /// <summary>
    /// Registers and associates a <see cref="TermState"/> with an leaf ordinal. The leaf ordinal should be
    /// derived from a <see cref="IndexReaderContext"/>'s leaf ord.
    /// </summary>
    public void Register(TermState state, int ord, int docFreq, long totalTermFreq)
    {
        Register(state, ord);
        AccumulateStatistics(docFreq, totalTermFreq);
    }

    /// <summary>
    /// Expert: Registers and associates a <see cref="TermState"/> with an leaf ordinal. The leaf ordinal
    /// should be derived from a <see cref="IndexReaderContext"/>'s leaf ord. On the contrary to <see cref="Register(TermState, int, int, long)"/> this method does NOT update term statistics.
    /// </summary>
    public void Register(TermState state, int ord)
    {
        if (Asserts.Enabled && !(state != null))
            throw new InvalidOperationException("state must not be null");
        if (Asserts.Enabled && !(ord >= 0 && ord < states.Length))
            throw new InvalidOperationException("ord>=0&&ord<states.length");
        if (Asserts.Enabled && !(states[ord] == null))
            throw new InvalidOperationException("state for ord: " + ord + " already registered");
        states[ord] = state;
    }

    /// <summary>
    /// Expert: Accumulate term statistics.
    /// </summary>
    public void AccumulateStatistics(int docFreq, long totalTermFreq)
    {
        if (Asserts.Enabled && !(docFreq >= 0))
            throw new InvalidOperationException("docFreq>=0");
        if (Asserts.Enabled && !(totalTermFreq >= 0))
            throw new InvalidOperationException("totalTermFreq>=0");
        if (Asserts.Enabled && !(docFreq <= totalTermFreq))
            throw new InvalidOperationException("docFreq<=totalTermFreq");
        this.docFreq += docFreq;
        this.totalTermFreq += totalTermFreq;
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="Func{TResult}"/> for a <see cref="TermState"/> for the given <see cref="LeafReaderContext"/>.
    /// This may return <c>null</c> if some cheap checks help figure out that this term doesn't exist
    /// in this leaf. The <see cref="Func{TResult}"/> may then also return <c>null</c> if the term doesn't exist.
    /// </para>
    /// <para>
    /// Calling this method typically schedules some I/O in the background, so it is recommended to
    /// retrieve <see cref="Func{TResult}"/>s across all required terms first before calling <c>Func.Get</c>
    /// on all <see cref="Func{TResult}"/>s so that the I/O for these terms can be performed in parallel.
    /// </para>
    /// </summary>
    /// <param name="ctx">the <see cref="LeafReaderContext"/> to get the <see cref="TermState"/> for.</param>
    /// <returns>a Supplier for a TermState.</returns>
    public IOSupplier<TermState> Get(LeafReaderContext ctx)
    {
        if (Asserts.Enabled && !(ctx.Ord >= 0 && ctx.Ord < states.Length))
            throw new InvalidOperationException("ctx.ord>=0&&ctx.ord<states.length");
        if (term == null)
        {
            if (states[ctx.Ord] == null)
            {
                return null;
            }
            else
            {
                return () => states[ctx.Ord];
            }
        }

        if (this.states[ctx.Ord] == null)
        {
            Terms terms = ctx.Reader.GetTerms(term.Field);
            if (terms == null)
            {
                this.states[ctx.Ord] = EmptyTermstate;
                return null;
            }

            TermsEnum termsEnum = terms.GetIterator();
            IOBooleanSupplier termExistsSupplier = termsEnum.PrepareSeekExact(term.Bytes);
            if (termExistsSupplier == null)
            {
                this.states[ctx.Ord] = EmptyTermstate;
                return null;
            }

            IOSupplier<TermState> stateSupplier = () =>
            {
                if (this.states[ctx.Ord] == null)
                {
                    if (termExistsSupplier.Get())
                    {
                        this.states[ctx.Ord] = termsEnum.GetTermState();
                    }
                    else
                    {
                        this.states[ctx.Ord] = EmptyTermstate;
                    }
                }

                TermState termState = this.states[ctx.Ord];
                return termState == EmptyTermstate ? null : termState;
            };
            if (termExistsSupplier.DoDefer())
            {
                return stateSupplier;
            }
            else
            {
                stateSupplier();
                TermState etermState = this.states[ctx.Ord];
                return etermState == EmptyTermstate ? null : (() => etermState);
            }
        }

        TermState termState = this.states[ctx.Ord];
        return termState == EmptyTermstate ? null : (() => termState);
    }

    /// <summary>
    /// Returns the accumulated document frequency of all <see cref="TermState"/> instances passed to <see cref="Register(TermState, int, int, long)"/>.
    /// </summary>
    /// <returns>the accumulated document frequency of all <see cref="TermState"/> instances passed to <see cref="Register(TermState, int, int, long)"/>.</returns>
    public int DocFreq
    {
        get
        {
            if (term != null)
            {
                throw new InvalidOperationException("Cannot call docFreq() when needsStats=false");
            }

            return docFreq;
        }
    }

    /// <summary>
    /// Returns the accumulated term frequency of all <see cref="TermState"/> instances passed to <see cref="Register(TermState, int, int, long)"/>.
    /// </summary>
    /// <returns>the accumulated term frequency of all <see cref="TermState"/> instances passed to <see cref="Register(TermState, int, int, long)"/>.</returns>
    public long TotalTermFreq
    {
        get
        {
            if (term != null)
            {
                throw new InvalidOperationException("Cannot call totalTermFreq() when needsStats=false");
            }

            return totalTermFreq;
        }
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("TermStates\n");
        foreach (TermState termState in states)
        {
            sb.Append("  state=");
            sb.Append(termState is null ? "null" : termState);
            sb.Append('\n');
        }

        return sb.ToString();
    }

    public override bool Equals(object obj)
    {
        return obj is TermStates ts && ts.docFreq == docFreq;
    }

    public override int GetHashCode()
    {
        return docFreq.GetHashCode();
    }

    public IOSupplier<TermState> this[LeafReaderContext ctx]
    {
        get
        {
            return Get(ctx);
        }
    }
}
