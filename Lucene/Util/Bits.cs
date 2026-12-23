using Lucene.Search;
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

namespace Lucene.Util;
public interface Bits
{
    /// <summary>
    /// Returns the value of the bit with the specified <code>index</code>.
    /// </summary>
    /// <param name = "index">index, should be non-negative and &lt; {@link #length()}. The result of passing
    ///     negative or out of bounds values is undefined by this interface, <b>just don't do it!</b></param>
    /// <returns><code>true</code> if the bit is set, <code>false</code> otherwise.</returns>
    bool Get(int index);
    /// <summary>
    /// Returns the number of bits in this set
    /// </summary>
    int Length();
    /// <summary>
    /// Apply this {@code Bits} instance to the given {@link FixedBitSet}, which starts at the given
    /// {@code offset}.
    /// 
    /// <p>{@code offset} must be non-negative. For each index {@code i} into {@code bitSet}, if {@code
    /// bitSet.get(i)} is set then {@code offset + i} must be less than {@link #length()}: bits of
    /// {@code bitSet} whose corresponding index into this instance is out of range are not covered.
    /// Implementations that can detect such a bit cheaply -- {@link FixedBitSet#applyMask} and the
    /// {@link LiveDocs} implementations do -- throw {@link IllegalArgumentException}; the default
    /// implementation below reads {@link #get(int)} out of bounds instead, which is undefined per
    /// {@link #get}.
    ///
    /// <p>Apart from that, this should behave the same way as the default implementation, which does
    /// the following:
    /// 
    /// <pre><code class="language-java">
    /// for (int i = bitSet.nextSetBit(0);
    ///     i != DocIdSetIterator.NO_MORE_DOCS;
    ///     i = i + 1 >= bitSet.length() ? DocIdSetIterator.NO_MORE_DOCS : bitSet.nextSetBit(i + 1)) {
    ///   if (get(offset + i) == false) {
    ///     bitSet.clear(i);
    ///   }
    /// }
    /// </code></pre>
    /// </summary>
    void ApplyMask(FixedBitSet bitSet, int offset)
    {
        for (int i = bitSet.NextSetBit(0); i != DocIdSetIterator.NO_MORE_DOCS; i = i + 1 >= bitSet.Length() ? DocIdSetIterator.NO_MORE_DOCS : bitSet.NextSetBit(i + 1))
        {
            if (Get(offset + i) == false)
            {
                bitSet.Clear(i);
            }
        }
    }

    internal static Bits[] EMPTY_ARRAY = new Bits[0];
    /// <summary>
    /// Bits impl of the specified length with all bits set.
    /// </summary>
    internal class MatchAllBits : Bits
    {
        internal readonly int len;
        public MatchAllBits(int len)
        {
            this.len = len;
        }

        public virtual bool Get(int index)
        {
            return true;
        }

        public virtual int Length()
        {
            return len;
        }
    }

    /// <summary>
    /// Bits impl of the specified length with no bits set.
    /// </summary>
    public class MatchNoBits : Bits
    {
        internal readonly int len;
        public MatchNoBits(int len)
        {
            this.len = len;
        }

        public virtual bool Get(int index)
        {
            return false;
        }

        public virtual int Length()
        {
            return len;
        }
    }

    bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}