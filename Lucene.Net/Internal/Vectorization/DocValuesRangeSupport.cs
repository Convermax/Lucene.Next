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
    /// </summary>
    /// <param name = "values">random-access reader for the doc values</param>
    /// <param name = "fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name = "toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name = "minValue">lower bound of the range (inclusive)</param>
    /// <param name = "maxValue">upper bound of the range (inclusive)</param>
    /// <param name = "bitSet">the bitset to fill</param>
    /// <param name = "offset">subtracted from each doc ID before setting the bit</param>
    void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset);
}