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

namespace Org.Apache.Lucene.Util;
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
    internal Bits[] EMPTY_ARRAY = new Bits[0];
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
    internal class MatchNoBits : Bits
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