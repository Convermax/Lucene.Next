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

namespace Lucene.Internal.Vectorization;
public interface DocValuesRangeSupport
{
    /// <summary>
    /// Fills {@code bitSet} with the doc IDs in {@code [fromDoc, toDoc)} whose values (read via {@code
    /// values}) are in {@code [minValue, maxValue]}.
    ///
    /// <p>Callers must ensure that {@code 0 <= fromDoc <= toDoc} and that every index in {@code
    /// [fromDoc, toDoc)} is valid for {@code values}. Otherwise, the behavior is undefined and
    /// implementations may throw exceptions.
    /// </summary>
    /// <param name = "values">random-access reader for the doc values</param>
    /// <param name = "fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name = "toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name = "minValue">lower bound of the range (inclusive)</param>
    /// <param name = "maxValue">upper bound of the range (inclusive)</param>
    /// <param name = "bitSet">the bitset to fill</param>
    /// <param name = "offset">subtracted from each doc ID before setting the bit</param>
    void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset);

    /// <summary>
    /// Fills {@code bitSet} with docs in {@code [fromDoc, toDoc)} whose sorted numeric values contain
    /// at least one value in {@code [minValue, maxValue]}.
    /// 
    /// <p>This method only supports <b>fixed-cardinality</b> fields where every document has exactly
    /// {@code cardinality} values stored contiguously starting at index {@code doc * cardinality}.
    ///
    /// <p>Callers must ensure that {@code 0 <= fromDoc <= toDoc} and that every index in {@code
    /// [(long) fromDoc * cardinality, (long) toDoc * cardinality)} is valid for {@code values}.
    /// Otherwise, the behavior is undefined and implementations may throw exceptions.
    /// </summary>
    /// <param name = "cardinality">number of values per document (must be &gt; 0)</param>
    void SortedNumericRangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, int cardinality, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        for (int doc = fromDoc; doc < toDoc; doc++)
        {
            long valueOffset = (long)(doc) * cardinality;
            for (int i = 0; i < cardinality; i++)
            {
                long value = values[valueOffset + i];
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