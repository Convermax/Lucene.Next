using Lucene.Search;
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

namespace Lucene.Index;
public sealed class TermStates
{
    private static readonly TermState EMPTY_TERMSTATE = new AnonymousTermState();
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
        if (Asserts.Enabled && !(context != null && context.isTopLevel))
            throw new InvalidOperationException("context!=null&&context.isTopLevel");
        topReaderContextIdentity = context.identity;
        docFreq = 0;
        totalTermFreq = 0;
        states = new TermState[context.Leaves().Count];
        this.term = term;
    }

    /// <summary>
    /// Creates an empty {@link TermStates} from a {@link IndexReaderContext}
    /// </summary>
    public TermStates(IndexReaderContext context) : this(null, context)
    {
    }

    /// <summary>
    /// Expert: Return whether this {@link TermStates} was built for the given {@link
    /// IndexReaderContext}. This is typically used for assertions.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public bool WasBuiltFor(IndexReaderContext context)
    {
        return topReaderContextIdentity == context.identity;
    }

    /// <summary>
    /// Creates a {@link TermStates} with an initial {@link TermState}, {@link IndexReader} pair.
    /// </summary>
    public TermStates(IndexReaderContext context, TermState state, int ord, int docFreq, long totalTermFreq) : this(null, context)
    {
        Register(state, ord, docFreq, totalTermFreq);
    }

    private record PendingTermLookup(Lucene.Index.TermsEnum termsEnum, IOBooleanSupplier supplier)
    {
    }

    /// <summary>
    /// Creates a {@link TermStates} from a top-level {@link IndexReaderContext} and the given {@link
    /// Term}. This method will lookup the given term in all context's leaf readers and register each
    /// of the readers containing the term in the returned {@link TermStates} using the leaf reader's
    /// ordinal.
    /// 
    /// <p>Note: the given context must be a top-level context.
    /// </summary>
    /// <param name = "needsStats">if {@code true} then all leaf contexts will be visited up-front to collect
    ///     term statistics. Otherwise, the {@link TermState} objects will be built only when requested</param>
    public static TermStates Build(IndexSearcher indexSearcher, Term term, bool needsStats)
    {
        IndexReaderContext context = indexSearcher.GetTopReaderContext();
        if (Asserts.Enabled && !(context != null))
            throw new InvalidOperationException("context!=null");
        TermStates perReaderTermState = new TermStates(needsStats ? null : term, context);
        if (needsStats)
        {
            PendingTermLookup[] pendingTermLookups = new PendingTermLookup[0];
            foreach (LeafReaderContext ctx in context.Leaves())
            {
                Terms terms = ctx.Reader().Terms(term.Field());
                if (terms == null)
                {
                    continue;
                }

                Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                // Schedule the I/O in the terms dictionary in the background.
                IOBooleanSupplier termExistsSupplier = termsEnum.PrepareSeekExact(term.Bytes());
                if (termExistsSupplier != null)
                {
                    pendingTermLookups = ArrayUtil.Grow(pendingTermLookups, ctx.ord + 1);
                    pendingTermLookups[ctx.ord] = new PendingTermLookup(termsEnum, termExistsSupplier);
                }
            }

            for (int ord = 0; ord < pendingTermLookups.Length; ++ord)
            {
                PendingTermLookup pendingTermLookup = pendingTermLookups[ord];
                if (pendingTermLookup != null && pendingTermLookup.supplier.Get())
                {
                    Lucene.Index.TermsEnum termsEnum = pendingTermLookup.termsEnum;
                    perReaderTermState.Register(termsEnum.TermState(), ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                }
            }
        }

        return perReaderTermState;
    }

    /// <summary>
    /// Clears the {@link TermStates} internal state and removes all registered {@link TermState}s
    /// </summary>
    public void Clear()
    {
        docFreq = 0;
        totalTermFreq = 0;
        DummyArrays.Fill(states, null);
    }

    /// <summary>
    /// Registers and associates a {@link TermState} with an leaf ordinal. The leaf ordinal should be
    /// derived from a {@link IndexReaderContext}'s leaf ord.
    /// </summary>
    public void Register(TermState state, int ord, int docFreq, long totalTermFreq)
    {
        Register(state, ord);
        AccumulateStatistics(docFreq, totalTermFreq);
    }

    /// <summary>
    /// Expert: Registers and associates a {@link TermState} with an leaf ordinal. The leaf ordinal
    /// should be derived from a {@link IndexReaderContext}'s leaf ord. On the contrary to {@link
    /// #register(TermState, int, int, long)} this method does NOT update term statistics.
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
    /// Returns a {@link Supplier} for a {@link TermState} for the given {@link LeafReaderContext}.
    /// This may return {@code null} if some cheap checks help figure out that this term doesn't exist
    /// in this leaf. The {@link Supplier} may then also return {@code null} if the term doesn't exist.
    /// 
    /// <p>Calling this method typically schedules some I/O in the background, so it is recommended to
    /// retrieve {@link Supplier}s across all required terms first before calling {@link Supplier#get}
    /// on all {@link Supplier}s so that the I/O for these terms can be performed in parallel.
    /// </summary>
    /// <param name = "ctx">the {@link LeafReaderContext} to get the {@link TermState} for.</param>
    /// <returns>a Supplier for a TermState.</returns>
    public IOSupplier<TermState> Get(LeafReaderContext ctx)
    {
        if (Asserts.Enabled && !(ctx.ord >= 0 && ctx.ord < states.Length))
            throw new InvalidOperationException("ctx.ord>=0&&ctx.ord<states.length");
        if (term == null)
        {
            if (states[ctx.ord] == null)
            {
                return null;
            }
            else
            {
                return (() => states[ctx.ord]);
            }
        }

        if (this.states[ctx.ord] == null)
        {
            Terms terms = ctx.Reader().Terms(term.Field());
            if (terms == null)
            {
                this.states[ctx.ord] = EMPTY_TERMSTATE;
                return null;
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            IOBooleanSupplier termExistsSupplier = termsEnum.PrepareSeekExact(term.Bytes());
            if (termExistsSupplier == null)
            {
                this.states[ctx.ord] = EMPTY_TERMSTATE;
                return null;
            }

            IOSupplier<TermState> stateSupplier = (() =>
            {
                if (this.states[ctx.ord] == null)
                {
                    if (termExistsSupplier.Get())
                    {
                        this.states[ctx.ord] = termsEnum.TermState();
                    }
                    else
                    {
                        this.states[ctx.ord] = EMPTY_TERMSTATE;
                    }
                }

                TermState termState = this.states[ctx.ord];
                return termState == EMPTY_TERMSTATE ? null : termState;
            });
            if (termExistsSupplier.DoDefer())
            {
                return stateSupplier;
            }
            else
            {
                stateSupplier();
                TermState etermState = this.states[ctx.ord];
                return etermState == EMPTY_TERMSTATE ? null : (() => etermState);
            }
        }

        TermState termState = this.states[ctx.ord];
        return termState == EMPTY_TERMSTATE ? null : (() => termState);
    }

    /// <summary>
    /// Returns the accumulated document frequency of all {@link TermState} instances passed to {@link
    /// #register(TermState, int, int, long)}.
    /// </summary>
    /// <returns>the accumulated document frequency of all {@link TermState} instances passed to {@link
    ///     #register(TermState, int, int, long)}.</returns>
    public int DocFreq()
    {
        if (term != null)
        {
            throw new InvalidOperationException("Cannot call docFreq() when needsStats=false");
        }

        return docFreq;
    }

    /// <summary>
    /// Returns the accumulated term frequency of all {@link TermState} instances passed to {@link
    /// #register(TermState, int, int, long)}.
    /// </summary>
    /// <returns>the accumulated term frequency of all {@link TermState} instances passed to {@link
    ///     #register(TermState, int, int, long)}.</returns>
    public long TotalTermFreq()
    {
        if (term != null)
        {
            throw new InvalidOperationException("Cannot call totalTermFreq() when needsStats=false");
        }

        return totalTermFreq;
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

    public Lucene.Util.IOSupplier<Lucene.Index.TermState> this[Lucene.Index.LeafReaderContext ctx]
    {
        get
        {
            return Get(ctx);
        }
    }
}