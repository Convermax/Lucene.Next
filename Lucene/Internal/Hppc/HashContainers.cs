using static Lucene.Util.BitUtil;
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

namespace Lucene.Internal.Hppc;
internal class HashContainers
{
    internal static readonly int DEFAULT_EXPECTED_ELEMENTS = 4;
    internal static readonly float DEFAULT_LOAD_FACTOR = 0.75F;
    /// <summary>
    /// Minimal sane load factor (99 empty slots per 100).
    /// </summary>
    internal static readonly float MIN_LOAD_FACTOR = 1 / 100.0F;
    /// <summary>
    /// Maximum sane load factor (1 empty slot per 100).
    /// </summary>
    internal static readonly float MAX_LOAD_FACTOR = 99 / 100.0F;
    /// <summary>
    /// Minimum hash buffer size.
    /// </summary>
    internal static readonly int MIN_HASH_ARRAY_LENGTH = 4;
    /// <summary>
    /// Maximum array size for hash containers (power-of-two and still allocable in Java, not a
    /// negative int).
    /// </summary>
    internal static readonly int MAX_HASH_ARRAY_LENGTH = unchecked((int)0x80000000 >>> 1);
    internal static readonly AtomicInt32 ITERATION_SEED = new AtomicInt32();
    internal static int IterationIncrement(int seed)
    {
        // Small odd integer.
        return 29 + ((seed & 7) << 1);
    }

    internal static int NextBufferSize(int arraySize, int elements, double loadFactor)
    {
        if (Asserts.Enabled && !(CheckPowerOfTwo(arraySize)))
            throw new InvalidOperationException("CheckPowerOfTwo(arraySize)");
        if (arraySize == MAX_HASH_ARRAY_LENGTH)
        {
            throw new BufferAllocationException("Maximum array size exceeded for this load factor (elements: %d, load factor: %f)", elements, loadFactor);
        }

        return arraySize << 1;
    }

    internal static int ExpandAtCount(int arraySize, double loadFactor)
    {
        if (Asserts.Enabled && !(CheckPowerOfTwo(arraySize)))
            throw new InvalidOperationException("CheckPowerOfTwo(arraySize)");
        // Take care of hash container invariant (there has to be at least one empty slot to ensure
        // the lookup loop finds either the element or an empty slot).
        return Math.Min(arraySize - 1, (int)(Math.Ceiling(arraySize * loadFactor)));
    }

    internal static bool CheckPowerOfTwo(int arraySize)
    {
        // These are internals, we can just assert without retrying.
        if (Asserts.Enabled && !(arraySize > 1))
            throw new InvalidOperationException("arraySize>1");
        if (Asserts.Enabled && !(NextHighestPowerOfTwo(arraySize) == arraySize))
            throw new InvalidOperationException("NextHighestPowerOfTwo(arraySize)==arraySize");
        return true;
    }

    internal static int MinBufferSize(int elements, double loadFactor)
    {
        if (elements < 0)
        {
            throw new ArgumentException("Number of elements must be >= 0: " + elements);
        }

        long length = (long)(Math.Ceiling(elements / loadFactor));
        if (length == elements)
        {
            length++;
        }

        length = Math.Max(MIN_HASH_ARRAY_LENGTH, NextHighestPowerOfTwo(length));
        if (length > MAX_HASH_ARRAY_LENGTH)
        {
            throw new BufferAllocationException("Maximum array size exceeded for this load factor (elements: %d, load factor: %f)", elements, loadFactor);
        }

        return (int)(length);
    }

    internal static void CheckLoadFactor(double loadFactor, double minAllowedInclusive, double maxAllowedInclusive)
    {
        if (loadFactor < minAllowedInclusive || loadFactor > maxAllowedInclusive)
        {
            throw new BufferAllocationException("The load factor should be in range [%.2f, %.2f]: %f", minAllowedInclusive, maxAllowedInclusive, loadFactor);
        }
    }
}