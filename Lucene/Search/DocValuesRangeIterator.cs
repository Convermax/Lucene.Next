using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A <see cref="TwoPhaseIterator"/> over doc values that skips documents with values that lie outside a
/// specific range, using a <see cref="SkipBlockRangeIterator"/> as an approximation
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class DocValuesRangeIterator : TwoPhaseIterator
{
    /// <summary>
    /// Creates a DocValuesRangeIterator over a NumericDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="min">skip documents with values lower than this</param>
    /// <param name="max">skip documents with values higher than this</param>
    public static DocValuesRangeIterator ForRange(NumericDocValues values, DocValuesSkipper skipper, long min, long max)
    {
        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() =>
        {
            long v = values.LongValue;
            return v >= min && v <= max;
        });
        if (skipper == null && values.HasBulkRange)
        {
            return new DenseNumericRangeIterator(values, check, 2, min, max);
        }

        return skipper == null ? new DocValuesValueRangeIterator(values, check, 2) : new BulkNumericRangeIterator(values, new SkipBlockRangeIterator(skipper, min, max), check, 2, min, max);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedNumericDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="min">skip documents with all values lower than this</param>
    /// <param name="max">skip documents with all values higher than this</param>
    public static DocValuesRangeIterator ForRange(SortedNumericDocValues values, DocValuesSkipper skipper, long min, long max)
    {
        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() =>
        {
            for (int i = 0; i < values.DocValueCount; i++)
            {
                long v = values.NextValue();
                if (v >= min)
                {
                    return v <= max;
                }
            }

            return false;
        });
        return skipper == null ? new DocValuesValueRangeIterator(values, check, 5) : new BulkSortedNumericRangeIterator(values, new SkipBlockRangeIterator(skipper, min, max), check, 2, min, max);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="min">skip documents with ordinal values lower than this</param>
    /// <param name="max">skip documents with ordinal values higher than this</param>
    public static DocValuesRangeIterator ForOrdinalRange(SortedDocValues values, DocValuesSkipper skipper, long min, long max)
    {
        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() =>
        {
            long ord = values.OrdValue;
            return ord >= min && ord <= max;
        });
        if (skipper == null && values.GetOrdsAhead() != null)
        {
            return new DenseSortedRangeIterator(values, check, 2, min, max);
        }

        return skipper == null ? new DocValuesValueRangeIterator(values, check, 2) : new BulkSortedRangeIterator(values, new SkipBlockRangeIterator(skipper, min, max), check, 2, min, max);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedSetDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="min">skip documents with all ordinal values lower than this</param>
    /// <param name="max">skip documents with all ordinal values higher than this</param>
    public static DocValuesRangeIterator ForOrdinalRange(SortedSetDocValues values, DocValuesSkipper skipper, long min, long max)
    {
        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() =>
        {
            for (int i = 0; i < values.DocValueCount; i++)
            {
                long v = values.NextOrd();
                if (v >= min)
                {
                    return v <= max;
                }
            }

            return false;
        });
        return skipper == null ? new DocValuesValueRangeIterator(values, check, 5) : new BulkOrdinalRangeIterator(values, new SkipBlockRangeIterator(skipper, min, max), check, 5);
    }

    /// <param name="Contiguous">true iff every ordinal in [min, max] is set, in which case the set is
    ///     equivalent to the contiguous range [min, max] and a cheaper range check can be used in
    ///     place of the per-doc bit lookup. Computed at construction time so callers don't have to
    ///     trust an undocumented invariant about the bounds of set bits in <c>ords</c>.</param>
    private record OrdinalSet(long Min, long Max, Func<long, bool> Ords, bool Contiguous)
    {
        internal virtual bool Disjoint(DocValuesSkipper skipper)
        {
            if (skipper == null)
            {
                return false;
            }

            return Min > skipper.MaxValue || Max < skipper.MinValue;
        }
    }

    private static OrdinalSet BuildOrdinalSet(TermsEnum termsEnum)
    {
        if (termsEnum.Next() == null)
        {
            return null;
        }

        long min = termsEnum.Ord;
        long max = min;
        long[] collected = new long[] { min };
        int count = 1;
        long prev = min;
        long distinctCount = 1;
        // Track distinct ords because a TermsEnum may yield duplicate ords.
        while (termsEnum.Next() != null)
        {
            long ord = termsEnum.Ord;
            if (ord != prev)
            {
                distinctCount++;
                prev = ord;
            }

            max = ord;
            if (count == collected.Length)
            {
                collected = ArrayUtil.Grow(collected);
            }

            collected[count++] = ord;
        }

        bool contiguous = distinctCount == max - min + 1;
        if (contiguous)
        {
            return new OrdinalSet(min, max, _ => true, true);
        }

        LongHashSet ords = new LongHashSet(count);
        for (int i = 0; i < count; i++)
        {
            ords.Add(collected[i]);
        }
        return new OrdinalSet(min, max, ords.Contains, false);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="terms">a TermsEnum containing the ordinal values to match</param>
    public static DocValuesRangeIterator ForOrdinalSet(SortedDocValues values, DocValuesSkipper skipper, TermsEnum terms)
    {
        OrdinalSet ordinalSet = BuildOrdinalSet(terms);
        if (ordinalSet == null || ordinalSet.Disjoint(skipper))
        {
            return new EmptyRangeIterator();
        }

        if (ordinalSet.Contiguous)
        {
            return ForOrdinalRange(values, skipper, ordinalSet.Min, ordinalSet.Max);
        }

        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() => ordinalSet.Ords(values.OrdValue));
        return skipper == null ? new DocValuesValueRangeIterator(values, check, 2) : new DocValuesBlockRangeIterator(values, new SkipBlockRangeIterator(skipper, ordinalSet.Min, ordinalSet.Max), check, 2);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedSetDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="terms">a TermsEnum containing the ordinal values to match</param>
    public static DocValuesRangeIterator ForOrdinalSet(SortedSetDocValues values, DocValuesSkipper skipper, TermsEnum terms)
    {
        OrdinalSet ordinalSet = BuildOrdinalSet(terms);
        return ForOrdinalSet(values, skipper, ordinalSet);
    }

    /// <summary>
    /// Creates a DocValuesRangeIterator over a SortedSetDocValues instance
    /// </summary>
    /// <param name="values">the doc values</param>
    /// <param name="skipper">an optional skipper to exclude non-matching blocks</param>
    /// <param name="minOrd">skip documents with all ordinal values lower than this</param>
    /// <param name="maxOrd">skip documents with all ordinal values higher than this</param>
    /// <param name="ords">skip documents with all values not in this set</param>
    public static DocValuesRangeIterator ForOrdinalSet(SortedSetDocValues values, DocValuesSkipper skipper, long minOrd, long maxOrd, LongBitSet ords)
    {
        // Pass contiguous=false: callers of this overload aren't required by the javadoc to keep all
        // set bits within [minOrd, maxOrd], so we can't infer contiguity from cardinality alone.
        return ForOrdinalSet(values, skipper, new OrdinalSet(minOrd, maxOrd, ords.Get, false));
    }

    private static DocValuesRangeIterator ForOrdinalSet(SortedSetDocValues values, DocValuesSkipper skipper, OrdinalSet ordinalSet)
    {
        if (ordinalSet == null || ordinalSet.Disjoint(skipper))
        {
            return new EmptyRangeIterator();
        }

        if (ordinalSet.Contiguous)
        {
            return ForOrdinalRange(values, skipper, ordinalSet.Min, ordinalSet.Max);
        }

        IOBooleanSupplier check = IOBooleanSupplier.ToSupplier(() =>
        {
            for (int i = 0; i < values.DocValueCount; i++)
            {
                long v = values.NextOrd();
                if (v > ordinalSet.Max)
                {
                    return false;
                }

                if (v >= ordinalSet.Min && ordinalSet.Ords(v))
                {
                    return true;
                }
            }

            return false;
        });
        return skipper == null ? new DocValuesValueRangeIterator(values, check, 5) : new DocValuesBlockRangeIterator(values, new SkipBlockRangeIterator(skipper, ordinalSet.Min, ordinalSet.Max), check, 5);
    }

    /// <summary>
    /// <para>
    /// Skip-indexed range iterator that confirms every candidate one doc at a time. Used for arbitrary
    /// ordinal sets, where even a YES block (all docs have a value within the [min, max] ord bounds)
    /// may contain docs whose ordinals fall in the gaps of the set, so there is no block-level
    /// shortcut and <c>intoBitSet</c> falls back to the per-doc <see cref="TwoPhaseIterator"/> default.
    /// </para>
    /// <para>
    /// The block-aware bulk variants extend this class and override <see cref="Matches()"/>, <c>DocIDRunEnd</c> and <c>IntoBitSet</c> to exploit the block classification.
    /// </para>
    /// </summary>
    private class DocValuesBlockRangeIterator : DocValuesRangeIterator
    {
        internal readonly SkipBlockRangeIterator blockIterator;
        internal readonly DocIdSetIterator disi;
        internal readonly IOBooleanSupplier predicate;
        private readonly float matchCost;
        internal DocValuesBlockRangeIterator(DocIdSetIterator disi, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost) : base(blockIterator)
        {
            this.disi = disi;
            this.blockIterator = blockIterator;
            this.predicate = predicate;
            this.matchCost = matchCost;
        }

        internal bool AdvanceDisi(int target)
        {
            if (disi.DocID >= target)
            {
                return disi.DocID == target;
            }

            return disi.Advance(target) == target;
        }

        public override bool Matches()
        {
            return AdvanceDisi(blockIterator.DocID) && predicate.Get();
        }

        public override float MatchCost => matchCost;
    }

    /// <summary>
    /// Base class for the block-aware variants: a whole YES run is set in one shot, a YesIfPresent
    /// run's present docs are marked via <see cref="DocIdSetIterator.IntoBitSet"/>, and only MAYBE runs need
    /// per-block confirmation. Subclasses supply the MAYBE handling in <c>IntoMaybeBlock</c>, which
    /// is the only piece that depends on the underlying doc-values type.
    /// </summary>
    private abstract class BulkBlockRangeIterator : DocValuesBlockRangeIterator
    {
        internal BulkBlockRangeIterator(DocIdSetIterator disi, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost) : base(disi, blockIterator, predicate, matchCost)
        {
        }

        public override bool Matches()
        {
            return blockIterator.GetMatch() switch
            {
                SkipBlockRangeIterator.Match.Yes => true,
                SkipBlockRangeIterator.Match.YesIfPresent => AdvanceDisi(blockIterator.DocID),
                SkipBlockRangeIterator.Match.Maybe => AdvanceDisi(blockIterator.DocID) && predicate.Get()
            };
        }

        public override int DocIDRunEnd
        {
            get
            {
                // DocIDRunEnd may be called on non-matches, so only YES proves that the current doc and the
                // rest of the run are actual matches.
                return blockIterator.GetMatch() switch
                {
                    SkipBlockRangeIterator.Match.Yes => blockIterator.DocIDRunEnd,
                    SkipBlockRangeIterator.Match.YesIfPresent or SkipBlockRangeIterator.Match.Maybe => blockIterator.DocID
                };
            }
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            while (blockIterator.DocID < upTo)
            {
                int blockStart = blockIterator.DocID;
                SkipBlockRangeIterator.Match match = blockIterator.GetMatch();
                int blockEnd = BlockEnd(upTo);
                switch (match)
                {
                    case SkipBlockRangeIterator.Match.Yes:
                        bitSet.Set(blockStart - offset, blockEnd - offset);
                        break;
                    case SkipBlockRangeIterator.Match.YesIfPresent:
                        {
                            // All present values are in range, so mark every doc that has a value. Delegate to
                            // intoBitSet so dense codecs can bulk-set the run rather than probing one doc at a
                            // time. Only advance forward; a preceding YES block leaves disi behind blockStart,
                            // while MAYBE/YesIfPresent blocks leave it at or past it.
                            if (disi.DocID < blockStart)
                            {
                                disi.Advance(blockStart);
                            }

                            disi.IntoBitSet(blockEnd, bitSet, offset);
                            break;
                        }

                    case SkipBlockRangeIterator.Match.Maybe:
                        IntoMaybeBlock(blockStart, blockEnd, bitSet, offset);
                        break;
                }

                blockIterator.Advance(blockEnd);
            }
        }

        /// <summary>
        /// Confirms the docs of a single MAYBE block in <c>[blockStart, blockEnd)</c>.
        /// </summary>
        internal abstract void IntoMaybeBlock(int blockStart, int blockEnd, FixedBitSet bitSet, int offset);

        // For MAYBE/YesIfPresent blocks this is the block boundary; for YES blocks it may extend
        // further via multi-level run expansion.
        private int BlockEnd(int upTo)
        {
            return Math.Min(upTo, blockIterator.DocIDRunEnd);
        }

        public sealed override void ApplyMask(int upTo, FixedBitSet bitSet, int offset)
        {
            int cursor = offset;
            FixedBitSet scratch = null;
            while (blockIterator.DocID < upTo)
            {
                int blockStart = blockIterator.DocID;
                if (cursor < blockStart)
                {
                    // [cursor, blockStart) doesn't intersect the query range at all -- clear all bits
                    // in this range
                    bitSet.Clear(cursor - offset, blockStart - offset);
                }

                SkipBlockRangeIterator.Match match = blockIterator.GetMatch();
                int blockEnd = BlockEnd(upTo);
                if (match != SkipBlockRangeIterator.Match.Yes && bitSet.NextSetBit(blockStart - offset, blockEnd - offset) != DocIdSetIterator.NoMoreDocs)
                {
                    int blockLength = blockEnd - blockStart;
                    if (scratch == null || scratch.Length < blockLength)
                    {
                        scratch = new FixedBitSet(blockLength);
                    }

                    if (match == SkipBlockRangeIterator.Match.YesIfPresent)
                    {
                        if (disi.DocID < blockStart)
                        {
                            disi.Advance(blockStart);
                        }

                        disi.IntoBitSet(blockEnd, scratch, blockStart);
                    }
                    else
                    {
                        IntoMaybeBlock(blockStart, blockEnd, scratch, blockStart);
                    }

                    FixedBitSet.AndRange(scratch, 0, bitSet, blockStart - offset, blockLength);
                    scratch.Clear(0, blockLength);
                }

                cursor = blockEnd;
                blockIterator.Advance(blockEnd);
            }

            if (cursor < upTo)
            {
                // The blockIterator has moved past upTo so any remaining bits above the cursor
                // do not match
                bitSet.Clear(cursor - offset, upTo - offset);
            }
        }
    }

    /// <summary>
    /// Bulk range iterator over single-valued numeric doc values.
    /// </summary>
    private sealed class BulkNumericRangeIterator : BulkBlockRangeIterator
    {
        private readonly NumericDocValues numericValues;
        private readonly long minValue;
        private readonly long maxValue;
        internal BulkNumericRangeIterator(NumericDocValues values, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost, long minValue, long maxValue) : base(values, blockIterator, predicate, matchCost)
        {
            this.numericValues = values;
            this.minValue = minValue;
            this.maxValue = maxValue;
        }

        internal override void IntoMaybeBlock(int blockStart, int blockEnd, FixedBitSet bitSet, int offset)
        {
            // numericValues is the same instance as disi, so a preceding matches() call may have
            // moved it beyond blockStart. Adjust the starting point to keep rangeIntoBitSet's
            // advanceExact calls forward-only.
            int from = Math.Max(blockStart, numericValues.DocID);
            numericValues.RangeIntoBitSet(from, blockEnd, minValue, maxValue, bitSet, offset);
        }
    }

    /// <summary>
    /// Bulk range iterator over multi-valued sorted-numeric doc values.
    /// </summary>
    private sealed class BulkSortedNumericRangeIterator : BulkBlockRangeIterator
    {
        private readonly SortedNumericDocValues sortedNumericValues;
        private readonly long minValue;
        private readonly long maxValue;
        internal BulkSortedNumericRangeIterator(SortedNumericDocValues values, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost, long minValue, long maxValue) : base(values, blockIterator, predicate, matchCost)
        {
            this.sortedNumericValues = values;
            this.minValue = minValue;
            this.maxValue = maxValue;
        }

        internal override void IntoMaybeBlock(int blockStart, int blockEnd, FixedBitSet bitSet, int offset)
        {
            // sortedNumericValues is the same instance as disi, so a preceding matches() call may have
            // moved it beyond blockStart. Adjust the starting point to keep rangeIntoBitSet's
            // advanceExact calls forward-only.
            int from = Math.Max(blockStart, sortedNumericValues.DocID);
            sortedNumericValues.RangeIntoBitSet(from, blockEnd, minValue, maxValue, bitSet, offset);
        }
    }

    /// <summary>
    /// Bulk range iterator over single-valued sorted (ordinal) doc values. Delegates MAYBE blocks to
    /// <c>SortedDocValues.OrdinalRangeIntoBitSet</c> so that dense packed implementations can use
    /// direct (SIMD) range evaluation over the ordinal array.
    /// </summary>
    private sealed class BulkSortedRangeIterator : BulkBlockRangeIterator
    {
        private readonly SortedDocValues sortedValues;
        private readonly long minOrd;
        private readonly long maxOrd;

        internal BulkSortedRangeIterator(SortedDocValues values, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost, long minOrd, long maxOrd) : base(values, blockIterator, predicate, matchCost)
        {
            this.sortedValues = values;
            this.minOrd = minOrd;
            this.maxOrd = maxOrd;
        }

        internal override void IntoMaybeBlock(int blockStart, int blockEnd, FixedBitSet bitSet, int offset)
        {
            // sortedValues is the same instance as disi, so a preceding matches() call may have
            // moved it beyond blockStart. Adjust the starting point.
            int from = Math.Max(blockStart, sortedValues.DocID);
            sortedValues.OrdinalRangeIntoBitSet(from, blockEnd, minOrd, maxOrd, bitSet, offset);
        }
    }

    /// <summary>
    /// Bulk range iterator over ordinal (sorted-set) doc values. There is no columnar range-decode
    /// like the numeric path, and for multi-valued we must check the predicate (which walks the
    /// per-doc ords), so MAYBE blocks confirm by visiting only docs that have a value.
    /// </summary>
    private sealed class BulkOrdinalRangeIterator : BulkBlockRangeIterator
    {
        internal BulkOrdinalRangeIterator(DocIdSetIterator values, SkipBlockRangeIterator blockIterator, IOBooleanSupplier predicate, float matchCost) : base(values, blockIterator, predicate, matchCost)
        {
        }

        internal override void IntoMaybeBlock(int blockStart, int blockEnd, FixedBitSet bitSet, int offset)
        {
            if (disi.DocID < blockStart)
            {
                disi.Advance(blockStart);
            }

            for (int doc = disi.DocID; doc < blockEnd; doc = disi.NextDoc())
            {
                if (predicate.Get())
                {
                    bitSet.Set(doc - offset);
                }
            }
        }
    }

    private class DocValuesValueRangeIterator : DocValuesRangeIterator
    {
        private readonly IOBooleanSupplier predicate;
        private readonly float matchCost;
        internal DocValuesValueRangeIterator(DocIdSetIterator disi, IOBooleanSupplier predicate, float matchCost) : base(disi)
        {
            this.predicate = predicate;
            this.matchCost = matchCost;
        }

        public override bool Matches()
        {
            return predicate.Get();
        }

        public override float MatchCost => matchCost;
    }

    /// <summary>
    /// Not in Java, which looks at the documents one by one where there is no skip index: every document has a value, and the values are compared in
    /// blocks.
    /// </summary>
    private abstract class DenseRangeIterator : DocValuesValueRangeIterator
    {
        private readonly DocIdSetIterator values;
        private FixedBitSet inRange;
        internal DenseRangeIterator(DocIdSetIterator values, IOBooleanSupplier predicate, float matchCost) : base(values, predicate, matchCost)
        {
            this.values = values;
        }

        internal abstract void RangeIntoBitSet(int from, int to, FixedBitSet bitSet, int offset);

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            int from = values.DocID;
            int to = (int)Math.Min(upTo, values.Cost);
            if (from < to)
            {
                RangeIntoBitSet(from, to, bitSet, offset);
                values.Advance(to);
            }
        }

        public override void ApplyMask(int upTo, FixedBitSet bitSet, int offset)
        {
            int length = Math.Min(bitSet.Length, upTo - offset);
            if (inRange == null || inRange.Length < length)
            {
                inRange = new FixedBitSet(length);
            }

            IntoBitSet(offset + length, inRange, offset);
            FixedBitSet.AndRange(inRange, 0, bitSet, 0, length);
            inRange.Clear(0, length);
            if (values.DocID < upTo)
            {
                values.Advance(upTo);
            }
        }
    }

    private sealed class DenseNumericRangeIterator : DenseRangeIterator
    {
        private readonly NumericDocValues values;
        private readonly long min;
        private readonly long max;
        internal DenseNumericRangeIterator(NumericDocValues values, IOBooleanSupplier predicate, float matchCost, long min, long max) : base(values, predicate, matchCost)
        {
            this.values = values;
            this.min = min;
            this.max = max;
        }

        internal override void RangeIntoBitSet(int from, int to, FixedBitSet bitSet, int offset)
        {
            values.RangeIntoBitSet(from, to, min, max, bitSet, offset);
        }
    }

    private sealed class DenseSortedRangeIterator : DenseRangeIterator
    {
        private readonly SortedDocValues values;
        private readonly long min;
        private readonly long max;
        internal DenseSortedRangeIterator(SortedDocValues values, IOBooleanSupplier predicate, float matchCost, long min, long max) : base(values, predicate, matchCost)
        {
            this.values = values;
            this.min = min;
            this.max = max;
        }

        internal override void RangeIntoBitSet(int from, int to, FixedBitSet bitSet, int offset)
        {
            values.OrdinalRangeIntoBitSet(from, to, min, max, bitSet, offset);
        }
    }

    private sealed class EmptyRangeIterator : DocValuesRangeIterator
    {
        internal EmptyRangeIterator() : base(DocIdSetIterator.Empty())
        {
        }

        public override bool Matches()
        {
            return false;
        }

        public override float MatchCost => 0;
    }

    private DocValuesRangeIterator(DocIdSetIterator approximation) : base(approximation)
    {
    }
}
