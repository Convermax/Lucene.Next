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

namespace Lucene.Search;
public abstract class TwoPhaseIterator
{
    public readonly DocIdSetIterator approximation;
    /// <summary>
    /// Takes the approximation to be returned by {@link #approximation}. Not null.
    /// </summary>
    protected TwoPhaseIterator(DocIdSetIterator approximation)
    {
        this.approximation = Objects.RequireNonNull(approximation);
    }

    /// <summary>
    /// Return a {@link DocIdSetIterator} view of the provided {@link TwoPhaseIterator}.
    /// </summary>
    public static DocIdSetIterator AsDocIdSetIterator(TwoPhaseIterator twoPhaseIterator)
    {
        return new TwoPhaseIteratorAsDocIdSetIterator(twoPhaseIterator);
    }

    /// <summary>
    /// If the given {@link DocIdSetIterator} has been created with {@link #asDocIdSetIterator}, then
    /// this will return the wrapped {@link TwoPhaseIterator}. Otherwise this returns {@code null}.
    /// </summary>
    public static TwoPhaseIterator Unwrap(DocIdSetIterator iterator)
    {
        if (iterator is TwoPhaseIteratorAsDocIdSetIterator tpi)
        {
            return tpi.twoPhaseIterator;
        }
        else
        {
            return null;
        }
    }

    private class TwoPhaseIteratorAsDocIdSetIterator : FilterDocIdSetIterator
    {
        internal readonly TwoPhaseIterator twoPhaseIterator;
        internal TwoPhaseIteratorAsDocIdSetIterator(TwoPhaseIterator twoPhaseIterator) : base(twoPhaseIterator.approximation)
        {
            this.twoPhaseIterator = twoPhaseIterator;
        }

        public override int NextDoc()
        {
            return DoNext(@in.NextDoc());
        }

        public override int Advance(int target)
        {
            return DoNext(@in.Advance(target));
        }

        private int DoNext(int doc)
        {
            for (;; doc = @in.NextDoc())
            {
                if (doc == NO_MORE_DOCS)
                {
                    return NO_MORE_DOCS;
                }
                else if (twoPhaseIterator.Matches())
                {
                    return doc;
                }
            }
        }
    }

    /// <summary>
    /// Return an approximation. The returned {@link DocIdSetIterator} is a superset of the matching
    /// documents, and each match needs to be confirmed with {@link #matches()} in order to know
    /// whether it matches or not.
    /// </summary>
    public virtual DocIdSetIterator Approximation()
    {
        return approximation;
    }

    /// <summary>
    /// Return whether the current doc ID that {@link #approximation()} is on matches. This method
    /// should only be called when the iterator is positioned -- ie. not when {@link
    /// DocIdSetIterator#docID()} is {@code -1} or {@link DocIdSetIterator#NO_MORE_DOCS} -- and at most
    /// once.
    /// </summary>
    public abstract bool Matches();
    /// <summary>
    /// An estimate of the expected cost to determine that a single document {@link #matches()}. This
    /// can be called before iterating the documents of {@link #approximation()}. Returns an expected
    /// cost in number of simple operations like addition, multiplication, comparing two numbers and
    /// indexing an array. The returned value must be positive.
    /// </summary>
    public abstract float MatchCost();
    /// <summary>
    /// Returns the end of the run of consecutive doc IDs that match this {@link TwoPhaseIterator} and
    /// that contains the current doc ID of the approximation, that is: one plus the last doc ID of the
    /// run.
    /// 
    /// <p><b>Note</b>: It is illegal to call this method when the approximation is exhausted or not
    /// positioned.
    /// 
    /// <p>The default implementation is conservative and returns the current doc ID of the
    /// approximation, i.e. it reports no matching run. Unlike a positioned {@link DocIdSetIterator} --
    /// whose current doc is by definition a match -- a positioned {@link TwoPhaseIterator} has not yet
    /// confirmed that the current doc matches, so the default cannot claim it as part of a matching
    /// run without a (potentially side-effecting) {@link #matches()} call. Callers must therefore
    /// treat a return value equal to {@code approximation().docID()} as "no known matching run" and
    /// fall back to per-doc {@link #matches()} confirmation. Implementations that can cheaply prove
    /// that a run of docs matches -- e.g. a doc-values skipper reporting a fully-matching block --
    /// should override this to return the real run end.
    /// </summary>
    public virtual int DocIDRunEnd()
    {
        return Approximation().DocID();
    }

    /// <summary>
    /// Load the doc IDs that both belong to the {@link #approximation()} and {@link #matches() match},
    /// and are in {@code [approximation().docID(), upTo)}, into {@code bitSet}, the document whose ID
    /// is {@code i} being stored at bit {@code i - offset}. Upon return the {@link #approximation()}
    /// is positioned on the first doc that is {@code >= upTo}, mirroring {@link
    /// DocIdSetIterator#intoBitSet}.
    /// 
    /// <p>The default implementation walks the {@link #approximation()} and confirms each doc with
    /// {@link #matches()} — i.e. it is functionally identical to the leap-frog evaluation, just
    /// writing into a bit set. Implementations that can confirm matches in bulk — for instance a
    /// vectorized scan over a columnar block — should override it; the bit set window is then
    /// collected in one shot rather than one doc at a time.
    /// </summary>
    public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        DocIdSetIterator approximation = Approximation();
        for (int doc = approximation.DocID(); doc < upTo; doc = approximation.NextDoc())
        {
            if (Matches())
            {
                bitSet.Set(doc - offset);
            }
        }
    }

    /// <summary>
    /// Confirms {@link #matches()} only for the doc IDs whose bit is set in {@code bitSet} (the
    /// document whose ID is {@code i} being stored at bit {@code i - offset}), clearing bits for docs
    /// that turn out not to match. Upon return {@link #approximation()} is positioned on the first doc
    /// that is {@code >= upTo}, mirroring {@link #intoBitSet}.
    ///
    /// <p>Prefer this over {@link #intoBitSet} followed by a separate intersection when {@code bitSet}
    /// already holds a candidate set narrowed down by other clauses of a conjunction: it avoids
    /// confirming matches for docs that are already known not to be candidates.
    ///
    /// <p>The default implementation walks the set bits of {@code bitSet} one at a time, advancing
    /// {@link #approximation()} to each and calling {@link #matches()}. Implementations that can
    /// classify a whole span of a sparse candidate set in bulk -- for instance a block-based skip
    /// index that can tell that an entire span is fully matching or fully non-matching without
    /// visiting doc values -- should override this.
    /// </summary>
    public virtual void ApplyMask(int upTo, FixedBitSet bitSet, int offset)
    {
        DocIdSetIterator approximation = Approximation();
        int upperBound = Math.Min(bitSet.Length(), upTo - offset);
        for (int i = bitSet.NextSetBit(0); i != DocIdSetIterator.NO_MORE_DOCS && i < upperBound; i = i + 1 >= bitSet.Length() ? DocIdSetIterator.NO_MORE_DOCS : bitSet.NextSetBit(i + 1))
        {
            int doc = offset + i;
            int approxDoc = approximation.DocID();
            if (approxDoc < doc)
            {
                approxDoc = approximation.Advance(doc);
            }

            if (approxDoc != doc || Matches() == false)
            {
                bitSet.Clear(i);
            }
        }

        if (approximation.DocID() < upTo)
        {
            approximation.Advance(upTo);
        }
    }
}