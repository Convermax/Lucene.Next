using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Returned by <see cref="Scorer.TwoPhaseIterator()"/> to expose an approximation of a <see cref="DocIdSetIterator"/>. When the <c>Approximation()</c>'s <see cref="DocIdSetIterator.NextDoc()"/> or
/// <see cref="DocIdSetIterator.Advance(int)"/> return, <c>Matches()</c> needs to be checked in order to
/// know whether the returned doc ID actually matches.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TwoPhaseIterator
{
    protected internal readonly DocIdSetIterator approximation;
    /// <summary>
    /// Takes the approximation to be returned by <see cref="Approximation"/>. Not null.
    /// </summary>
    protected TwoPhaseIterator(DocIdSetIterator approximation)
    {
        this.approximation = Objects.RequireNonNull(approximation);
    }

    /// <summary>
    /// Return a <see cref="DocIdSetIterator"/> view of the provided <see cref="TwoPhaseIterator"/>.
    /// </summary>
    public static DocIdSetIterator AsDocIdSetIterator(TwoPhaseIterator twoPhaseIterator)
    {
        return new TwoPhaseIteratorAsDocIdSetIterator(twoPhaseIterator);
    }

    /// <summary>
    /// If the given <see cref="DocIdSetIterator"/> has been created with <see cref="AsDocIdSetIterator"/>, then
    /// this will return the wrapped <see cref="TwoPhaseIterator"/>. Otherwise this returns <c>null</c>.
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
            for (; ; doc = @in.NextDoc())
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
    /// Return an approximation. The returned <see cref="DocIdSetIterator"/> is a superset of the matching
    /// documents, and each match needs to be confirmed with <see cref="Matches()"/> in order to know
    /// whether it matches or not.
    /// </summary>
    public virtual DocIdSetIterator Approximation()
    {
        return approximation;
    }

    /// <summary>
    /// Return whether the current doc ID that <see cref="Approximation()"/> is on matches. This method
    /// should only be called when the iterator is positioned -- ie. not when <see cref="DocIdSetIterator.DocID()"/> is <c>-1</c> or <see cref="DocIdSetIterator.NO_MORE_DOCS"/> -- and at most
    /// once.
    /// </summary>
    public abstract bool Matches();
    /// <summary>
    /// An estimate of the expected cost to determine that a single document <see cref="Matches()"/>. This
    /// can be called before iterating the documents of <see cref="Approximation()"/>. Returns an expected
    /// cost in number of simple operations like addition, multiplication, comparing two numbers and
    /// indexing an array. The returned value must be positive.
    /// </summary>
    public abstract float MatchCost();
    /// <summary>
    /// <para>
    /// Returns the end of the run of consecutive doc IDs that match this <see cref="TwoPhaseIterator"/> and
    /// that contains the current doc ID of the approximation, that is: one plus the last doc ID of the
    /// run.
    /// </para>
    /// <para>
    /// <b>Note</b>: It is illegal to call this method when the approximation is exhausted or not
    /// positioned.
    /// </para>
    /// <para>
    /// The default implementation is conservative and returns the current doc ID of the
    /// approximation, i.e. it reports no matching run. Unlike a positioned <see cref="DocIdSetIterator"/> --
    /// whose current doc is by definition a match -- a positioned <see cref="TwoPhaseIterator"/> has not yet
    /// confirmed that the current doc matches, so the default cannot claim it as part of a matching
    /// run without a (potentially side-effecting) <see cref="Matches()"/> call. Callers must therefore
    /// treat a return value equal to <c>approximation().docID()</c> as "no known matching run" and
    /// fall back to per-doc <see cref="Matches()"/> confirmation. Implementations that can cheaply prove
    /// that a run of docs matches -- e.g. a doc-values skipper reporting a fully-matching block --
    /// should override this to return the real run end.
    /// </para>
    /// </summary>
    public virtual int DocIDRunEnd()
    {
        return Approximation().DocID();
    }

    /// <summary>
    /// <para>
    /// Load the doc IDs that both belong to the <see cref="Approximation()"/> and <see cref="Matches()">match</see>,
    /// and are in <c>[approximation().docID(), upTo)</c>, into <c>bitSet</c>, the document whose ID
    /// is <c>i</c> being stored at bit <c>i - offset</c>. Upon return the <see cref="Approximation()"/>
    /// is positioned on the first doc that is <c>&gt;= upTo</c>, mirroring <see cref="DocIdSetIterator.IntoBitSet"/>.
    /// </para>
    /// <para>
    /// The default implementation walks the <see cref="Approximation()"/> and confirms each doc with
    /// <see cref="Matches()"/> — i.e. it is functionally identical to the leap-frog evaluation, just
    /// writing into a bit set. Implementations that can confirm matches in bulk — for instance a
    /// vectorized scan over a columnar block — should override it; the bit set window is then
    /// collected in one shot rather than one doc at a time.
    /// </para>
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
    /// <para>
    /// Confirms <see cref="Matches()"/> only for the doc IDs whose bit is set in <c>bitSet</c> (the
    /// document whose ID is <c>i</c> being stored at bit <c>i - offset</c>), clearing bits for docs
    /// that turn out not to match. Upon return <see cref="Approximation()"/> is positioned on the first doc
    /// that is <c>&gt;= upTo</c>, mirroring <see cref="IntoBitSet"/>.
    /// </para>
    /// <para>
    /// Prefer this over <see cref="IntoBitSet"/> followed by a separate intersection when <c>bitSet</c>
    /// already holds a candidate set narrowed down by other clauses of a conjunction: it avoids
    /// confirming matches for docs that are already known not to be candidates.
    /// </para>
    /// <para>
    /// The default implementation walks the set bits of <c>bitSet</c> one at a time, advancing
    /// <see cref="Approximation()"/> to each and calling <see cref="Matches()"/>. Implementations that can
    /// classify a whole span of a sparse candidate set in bulk -- for instance a block-based skip
    /// index that can tell that an entire span is fully matching or fully non-matching without
    /// visiting doc values -- should override this.
    /// </para>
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
