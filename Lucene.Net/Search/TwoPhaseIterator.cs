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

namespace Org.Apache.Lucene.Search;
public abstract class TwoPhaseIterator
{
    protected readonly DocIdSetIterator approximation;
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
        if (iterator is TwoPhaseIteratorAsDocIdSetIterator)
        {
            return ((TwoPhaseIteratorAsDocIdSetIterator)(iterator)).twoPhaseIterator;
        }
        else
        {
            return null;
        }
    }

    private class TwoPhaseIteratorAsDocIdSetIterator : DocIdSetIterator
    {
        internal readonly TwoPhaseIterator twoPhaseIterator;
        internal readonly DocIdSetIterator approximation;
        internal TwoPhaseIteratorAsDocIdSetIterator(TwoPhaseIterator twoPhaseIterator)
        {
            this.twoPhaseIterator = twoPhaseIterator;
            this.approximation = twoPhaseIterator.approximation;
        }

        public override int DocID()
        {
            return approximation.DocID();
        }

        public override int NextDoc()
        {
            return DoNext(approximation.NextDoc());
        }

        public override int Advance(int target)
        {
            return DoNext(approximation.Advance(target));
        }

        private int DoNext(int doc)
        {
            for (;; doc = approximation.NextDoc())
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

        public override long Cost()
        {
            return approximation.Cost();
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
}