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

internal sealed class PanamaDocValuesRangeSupport : DocValuesRangeSupport
{
    internal static readonly PanamaDocValuesRangeSupport INSTANCE = new PanamaDocValuesRangeSupport();
    private static readonly VectorSpecies<long> LONG_SPECIES = LongVector.SPECIES_PREFERRED;
    private PanamaDocValuesRangeSupport()
    {
    }

    public void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        int vectorLen = LONG_SPECIES.Length;
        // Scratch buffer for loading values before SIMD comparison
        long[] scratch = new long[vectorLen];
        int loopBound = fromDoc + LONG_SPECIES.LoopBound(toDoc - fromDoc);
        // SIMD loop: load vectorLen values into scratch, compare all at once
        for (int d = fromDoc; d < loopBound; d += vectorLen)
        {
            for (int i = 0; i < vectorLen; i++)
            {
                scratch[i] = values[d + i];
            }

            LongVector v = LongVector.FromArray(LONG_SPECIES, scratch, 0);
            VectorMask<long> inRange = v.Compare(VectorOperators.GE, minValue).And(v.Compare(VectorOperators.LE, maxValue));
            long maskBits = inRange.ToLong();
            if (maskBits != 0)
            {
                bitSet.OrMask(d - offset, maskBits, vectorLen);
            }
        }

        // Scalar tail for remaining docs
        for (int d = loopBound; d < toDoc; d++)
        {
            long v = values[d];
            if (v >= minValue && v <= maxValue)
            {
                bitSet.Set(d - offset);
            }
        }
    }

    public void SortedNumericRangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, int cardinality, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        if (!(cardinality > 0))
            throw new InvalidOperationException("cardinality must be positive: " + cardinality);
        int vectorLen = LONG_SPECIES.Length;
        int docsPerVector = vectorLen / cardinality;
        if (docsPerVector == 0 || vectorLen % cardinality != 0)
        {
            DefaultDocValuesRangeSupport.INSTANCE.SortedNumericRangeIntoBitSet(values, fromDoc, toDoc, cardinality, minValue, maxValue, bitSet, offset);
            return;
        }

        long[] scratch = new long[vectorLen];
        int vectorDocEnd = fromDoc + (toDoc - fromDoc) / docsPerVector * docsPerVector;
        int doc = fromDoc;
        for (; doc < vectorDocEnd; doc += docsPerVector)
        {
            long valueOffset = (long)(doc) * cardinality;
            for (int lane = 0; lane < vectorLen; lane++)
            {
                scratch[lane] = values[valueOffset + lane];
            }

            LongVector vector = LongVector.FromArray(LONG_SPECIES, scratch, 0);
            // Flat range check on all lanes. Equivalent to the scalar early-break on sorted values:
            // a value outside [min,max] that is >= min must be > max, so its lane stays unset, and
            // collapseToDocMask OR-reduces lanes per doc to match "any value in range" semantics.
            VectorMask<long> inRange = vector.Compare(VectorOperators.GE, minValue).And(vector.Compare(VectorOperators.LE, maxValue));
            long docMask = CollapseToDocMask(inRange.ToLong(), cardinality, docsPerVector);
            if (docMask != 0)
            {
                bitSet.OrMask(doc - offset, docMask, docsPerVector);
            }
        }

        DefaultDocValuesRangeSupport.INSTANCE.SortedNumericRangeIntoBitSet(values, doc, toDoc, cardinality, minValue, maxValue, bitSet, offset);
    }

    private static long CollapseToDocMask(long valueMask, int cardinality, int docsPerVector)
    {
        long valueMaskPerDoc = (1L << cardinality) - 1L;
        long docMask = 0L;
        for (int d = 0; d < docsPerVector; d++)
        {
            long perDoc = (valueMask >>> (d * cardinality)) & valueMaskPerDoc;
            if (perDoc != 0)
            {
                docMask |= 1L << d;
            }
        }

        return docMask;
    }
}
