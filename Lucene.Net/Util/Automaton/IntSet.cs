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

namespace Org.Apache.Lucene.Util.Automaton;
internal abstract class IntSet
{
    /// <summary>
    /// Return an array representation of this int set's values. Values are valid for indices [0,
    /// {@link #size()}). If this is a mutable int set, then changes to the set are not guaranteed to
    /// be visible in this array.
    /// </summary>
    /// <returns>an array containing the values for this set, guaranteed to be at least {@link #size()}
    ///     elements</returns>
    internal abstract int[] GetArray();
    /// <summary>
    /// Guaranteed to be less than or equal to the length of the array returned by {@link #getArray()}.
    /// </summary>
    /// <returns>The number of values in this set.</returns>
    internal abstract int Size();
    internal abstract long LongHashCode();
    public override int GetHashCode()
    {
        return Long.GetHashCode(LongHashCode());
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is IntSet))
            return false;
        IntSet that = (IntSet)(o);
        return LongHashCode() == that.LongHashCode() && DummyArrays.Equals(GetArray(), 0, Size(), that.GetArray(), 0, that.Count);
    }
}