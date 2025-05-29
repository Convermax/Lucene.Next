using Org.Apache.Lucene.Util;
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
public abstract class DocIdSet : Accountable
{
    /// <summary>
    /// An empty {@code DocIdSet} instance
    /// </summary>
    public static readonly DocIdSet EMPTY = new AnonymousDocIdSet();
    private sealed class AnonymousDocIdSet : DocIdSet
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.Empty();
        }

        // we explicitly provide no random access, as this filter is 100% sparse and iterator exits
        // faster
        public override Bits Bits()
        {
            return null;
        }

        public override long RamBytesUsed()
        {
            return 0L;
        }
    }

    /// <summary>
    /// A {@code DocIdSet} that matches all doc ids up to a specified doc (exclusive).
    /// </summary>
    public static DocIdSet All(int maxDoc)
    {
        return new AnonymousDocIdSet1(maxDoc);
    }

    private sealed class AnonymousDocIdSet1 : DocIdSet
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.All(maxDoc);
        }

        public override Bits Bits()
        {
            return new Bits.MatchAllBits(maxDoc);
        }

        public override long RamBytesUsed()
        {
            return sizeof(int);
        }

        private readonly int maxDoc;
        public AnonymousDocIdSet1(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }

    /// <summary>
    /// Provides a {@link DocIdSetIterator} to access the set. This implementation can return <code>
    /// null</code> if there are no docs that match.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    // TODO: somehow this class should express the cost of
    // iteration vs the cost of random access Bits; for
    // expensive Filters (e.g. distance < 1 km) we should use
    // bits() after all other Query/Filters have matched, but
    // this is the opposite of what bits() is for now
    // (down-low filtering using e.g. FixedBitSet)
    /// <summary>
    /// Optionally provides a {@link Bits} interface for random access to matching documents.
    /// </summary>
    /// <returns>{@code null}, if this {@code DocIdSet} does not support random access. In contrast to
    ///     {@link #iterator()}, a return value of {@code null} <b>does not</b> imply that no documents
    ///     match the filter! The default implementation does not provide random access, so you only
    ///     need to implement this method if your DocIdSet can guarantee random access to every docid
    ///     in O(1) time without external disk access (as {@link Bits} interface cannot throw {@link
    ///     IOException}). This is generally true for bit sets like {@link
    ///     org.apache.lucene.util.FixedBitSet}, which return itself if they are used as {@code
    ///     DocIdSet}.</returns>
    public virtual Bits Bits()
    {
        return null;
    }

    public abstract long RamBytesUsed();
}