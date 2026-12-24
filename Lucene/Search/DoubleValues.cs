namespace Lucene.Search;

/// <summary>
/// Per-segment, per-document double values, which can be calculated at search-time
/// </summary>
public abstract class DoubleValues
{
    /// <summary>
    /// Get the double value for the current document
    /// </summary>
    public abstract double DoubleValue();
    /// <summary>
    /// Advance this instance to the given document id
    /// </summary>
    /// <returns>true if there is a value for this document</returns>
    public abstract bool AdvanceExact(int doc);

    /// <summary>
    /// Advance this instance to the given target document id to compute block-level upper bounds.
    /// Default implementation returns <see cref="DocIdSetIterator.NO_MORE_DOCS"/>.
    /// </summary>
    public virtual int AdvanceShallow(int target)
    {
        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Optionally start loading whatever is needed to compute the value of the given document, without
    /// waiting for it to become available. This lets a caller that knows several upcoming documents
    /// keep more than one load in flight, which matters when the values live on slow storage. Callers
    /// must still call <see cref="AdvanceExact"/> before <see cref="DoubleValue()"/>; documents must be
    /// prefetched in the same order in which they are later advanced to. The default is a no-op.
    /// </summary>
    /// <param name="doc">the document whose value will be needed later</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void Prefetch(int doc)
    {
    }

    /// <summary>
    /// Return the maximum score that documents between the current position and <c>upTo</c> can
    /// produce. Default implementation returns <c>float.POSITIVE_INFINITY</c>.
    /// </summary>
    public virtual float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    /// <summary>
    /// Return the minimum score that documents between the current position and <c>upTo</c> can
    /// produce. Default implementation returns <c>float.NEGATIVE_INFINITY</c>.
    /// </summary>
    public virtual float GetMinScore(int upTo)
    {
        return float.NegativeInfinity;
    }

    /// <summary>
    /// Wrap a DoubleValues instance, returning a default if the wrapped instance has no value
    /// </summary>
    public static DoubleValues WithDefault(DoubleValues @in, double missingValue)
    {
        return new AnonymousDoubleValues(@in, missingValue);
    }

    private sealed class AnonymousDoubleValues : DoubleValues
    {
        internal bool hasValue = false;
        public override double DoubleValue()
        {
            return hasValue ? @in.DoubleValue() : missingValue;
        }

        public override bool AdvanceExact(int doc)
        {
            hasValue = @in.AdvanceExact(doc);
            return true;
        }

        private readonly DoubleValues @in;
        private readonly double missingValue;
        public AnonymousDoubleValues(DoubleValues @in, double missingValue)
        {
            this.@in = @in;
            this.missingValue = missingValue;
        }

        public override int AdvanceShallow(int target)
        {
            return @in.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            float maxScore = @in.GetMaxScore(upTo);
            // Ahead of Java: #17051, documents without a value get the missing value
            float missingScore = (float)missingValue;
            if (missingScore < missingValue)
            {
                missingScore = MathUtils.NextUp(missingScore);
            }

            return missingScore > maxScore ? missingScore : maxScore;
        }
    }

    /// <summary>
    /// An empty DoubleValues instance that always returns <c>false</c> from <see cref="AdvanceExact(int)"/>
    /// </summary>
    public static readonly DoubleValues EMPTY = new AnonymousDoubleValues1();
    private sealed class AnonymousDoubleValues1 : DoubleValues
    {
        public override double DoubleValue()
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int doc)
        {
            return false;
        }
    }
}
