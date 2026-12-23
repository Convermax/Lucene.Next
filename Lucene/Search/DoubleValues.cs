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
    /// Default implementation returns {@link DocIdSetIterator#NO_MORE_DOCS}.
    /// </summary>
    public virtual int AdvanceShallow(int target)
    {
        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Optionally start loading whatever is needed to compute the value of the given document, without
    /// waiting for it to become available. This lets a caller that knows several upcoming documents
    /// keep more than one load in flight, which matters when the values live on slow storage. Callers
    /// must still call {@link #advanceExact} before {@link #doubleValue()}; documents must be
    /// prefetched in the same order in which they are later advanced to. The default is a no-op.
    /// </summary>
    /// <param name = "doc">the document whose value will be needed later</param>
    /// <remarks>@lucene.experimental</remarks>
    public virtual void Prefetch(int doc)
    {
    }

    /// <summary>
    /// Return the maximum score that documents between the current position and {@code upTo} can
    /// produce. Default implementation returns {@link Float#POSITIVE_INFINITY}.
    /// </summary>
    public virtual float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    /// <summary>
    /// Return the minimum score that documents between the current position and {@code upTo} can
    /// produce. Default implementation returns {@link Float#NEGATIVE_INFINITY}.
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
            return @in.GetMaxScore(upTo);
        }
    }

    /// <summary>
    /// An empty DoubleValues instance that always returns {@code false} from {@link
    /// #advanceExact(int)}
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