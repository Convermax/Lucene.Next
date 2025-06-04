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
public abstract class SortedNumericDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedNumericDocValues()
    {
    }

    /// <summary>
    /// Iterates to the next value in the current document. Do not call this more than {@link
    /// #docValueCount} times for the document.
    /// </summary>
    public abstract long NextValue();
    /// <summary>
    /// Retrieves the number of values for the current document. This must always be greater than zero.
    /// It is illegal to call this method after {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    public abstract int DocValueCount();
    /// <summary>
    /// Fills a {@link FixedBitSet} with the doc IDs in {@code [fromDoc, toDoc)} whose sorted numeric
    /// values contain at least one value in {@code [minValue, maxValue]}.
    /// 
    /// <p>The default implementation falls back to per-doc evaluation via {@link #advanceExact(int)},
    /// {@link #docValueCount()}, and {@link #nextValue()}. Subclasses with random-access storage can
    /// override this to avoid per-doc virtual dispatch.
    /// 
    /// <p>Callers should not rely on the final iterator position after this method returns.
    /// Implementations may advance through some or all of the requested range.
    /// </summary>
    /// <param name = "fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name = "toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name = "minValue">lower bound of the range (inclusive)</param>
    /// <param name = "maxValue">upper bound of the range (inclusive)</param>
    /// <param name = "bitSet">the bitset to fill</param>
    /// <param name = "offset">subtracted from each doc ID before setting the bit</param>
    public virtual void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        for (int doc = fromDoc; doc < toDoc; doc++)
        {
            if (AdvanceExact(doc))
            {
                for (int i = 0, count = DocValueCount(); i < count; i++)
                {
                    long value = NextValue();
                    if (value >= minValue)
                    {
                        if (value <= maxValue)
                        {
                            bitSet.Set(doc - offset);
                        }

                        break;
                    }
                }
            }
        }
    }
}