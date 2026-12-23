using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Search;
using static J2N.DummyAssert;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Tests.Util.LuceneTestCase;
using static Lucene.Tests.Util.RandomLongValues;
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
using System.Globalization;

namespace Lucene.Tests.Index;
/// <summary>
/// Fuzzes the bulk methods of {@link NumericDocValues} and {@link SortedNumericDocValues}.
/// </summary>
internal sealed class NumericDocValuesBulkFuzz : DocValuesBulkFuzz
{
    private readonly RandomLongValues[] regions;
    // the values of each doc by id, in ascending order, which are empty if the doc has no value
    private readonly long[][] values;

    internal NumericDocValuesBulkFuzz(Kind kind, Distribution distribution, ReaderWrapper readerWrapper) : base(kind, readerWrapper)
    {
        Random random = LuceneTestCase.Random();

        regions = new RandomLongValues[random.NextInt(4) == 0 ? random.NextInt(2, 4) : 1];
        regions[0] = RandomLongValues.Of(random, distribution);
        for (int i = 1; i < regions.Length; i++)
        {
            regions[i] = RandomLongValues.Random(random);
        }

        double missingProbability = new double[] { 0, 0, 0.3, 0.9 }[random.NextInt(4)];
        int maxValuesPerDoc = kind == Kind.SORTED_NUMERIC && random.NextBoolean() ? random.NextInt(2, 8) : 1;
        values = new long[numDocs][];
        for (int id = 0; id < numDocs; id++)
        {
            RandomLongValues region = regions[(int)((long)id * regions.Length / numDocs)];
            int numValues = random.NextDouble() < missingProbability ? 0 : random.NextInt(1, maxValuesPerDoc + 1);
            values[id] = new long[numValues];
            for (int i = 0; i < numValues; i++)
            {
                values[id][i] = region.NextValue();
            }

            DummyArrays.Sort(values[id]);
        }
    }

    internal override bool HasValue(int id)
    {
        return values[id].Length > 0;
    }

    internal override void AddFields(Lucene.Document.Document doc, int id)
    {
        foreach (long value in values[id])
        {
            doc.Add(kind switch
            {
                Kind.NUMERIC => skipIndex ? NumericDocValuesField.IndexedField(FIELD, value) : new NumericDocValuesField(FIELD, value),
                Kind.SORTED_NUMERIC => skipIndex ? SortedNumericDocValuesField.IndexedField(FIELD, value) : new SortedNumericDocValuesField(FIELD, value),
                // $CASES-OMITTED$
                _ => throw new InvalidOperationException(kind.ToString())
            });
        }
    }

    // updates are only checked against the model, so they are not combined with a skip index
    internal override void ApplyUpdates(RandomIndexWriter writer)
    {
        Random random = LuceneTestCase.Random();
        if (kind != Kind.NUMERIC || skipIndex || random.NextBoolean())
        {
            return;
        }

        int numUpdates = random.NextInt(numDocs / 4 + 1);
        for (int i = 0; i < numUpdates; i++)
        {
            int id = random.NextInt(numDocs);
            if (values[id].Length == 1)
            {
                values[id][0] = regions[0].NextValue();
                writer.UpdateNumericDocValue(IdTerm(id), FIELD, values[id][0]);
            }
        }
    }

    internal override SegmentCheck NewSegmentCheck(LeafReader reader)
    {
        return new NumericSegmentCheck(this, reader);
    }

    private static bool AnyValueIn(long[] docValues, Bounds bounds)
    {
        foreach (long value in docValues)
        {
            if (bounds.Contains(value))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class NumericSegmentCheck : SegmentCheck
    {
        private readonly NumericDocValuesBulkFuzz outer;

        internal NumericSegmentCheck(NumericDocValuesBulkFuzz outer, LeafReader reader) : base(outer, reader)
        {
            this.outer = outer;
        }

        // the single values of sorted numeric doc values are numeric doc values, which may be
        // implemented differently
        private NumericDocValues NewNumeric()
        {
            switch (outer.kind)
            {
                case Kind.NUMERIC:
                    return reader.GetNumericDocValues(FIELD);
                case Kind.SORTED_NUMERIC:
                    {
                        SortedNumericDocValues sortedNumeric = reader.GetSortedNumericDocValues(FIELD);
                        return sortedNumeric == null ? null : DocValues.UnwrapSingleton(sortedNumeric);
                    }
                    // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(outer.kind.ToString());
            }
        }

        internal override DocIdSetIterator NewIterator()
        {
            if (outer.kind == Kind.SORTED_NUMERIC && LuceneTestCase.Random().NextBoolean())
            {
                return reader.GetSortedNumericDocValues(FIELD);
            }

            NumericDocValues numeric = NewNumeric();
            return numeric != null ? numeric : outer.kind == Kind.NUMERIC ? null : reader.GetSortedNumericDocValues(FIELD);
        }

        internal override void CheckExtras()
        {
            CheckLongValues();
            CheckRangeIntoBitSet();
        }

        // reads the values of some docs at once, with offsets in the arrays of docs and values
        private void CheckLongValues()
        {
            Random random = LuceneTestCase.Random();
            for (int round = 0; round < 3; round++)
            {
                NumericDocValues numeric = NewNumeric();
                if (numeric == null)
                {
                    return;
                }

                Batch batch = RandomBatch();
                long defaultValue = random.NextLong();
                long[] actual = new long[batch.valuesOffset + batch.size];
                numeric.LongValues(batch.size, batch.docs, batch.docsOffset, actual, batch.valuesOffset, defaultValue);
                for (int i = 0; i < batch.size; i++)
                {
                    int doc = batch.docs[batch.docsOffset + i];
                    if (IsLive(doc))
                    {
                        long expected = outer.HasValue(ids[doc]) ? outer.values[ids[doc]][0] : defaultValue;
                        AssertEquals("bulk value of doc " + doc, expected, actual[batch.valuesOffset + i]);
                    }
                }
            }
        }

        // fills bit sets with the docs that have a value in a range, from an iterator that is not
        // positioned, or that is positioned before the range
        private void CheckRangeIntoBitSet()
        {
            Random random = LuceneTestCase.Random();
            for (int round = 0; round < 5; round++)
            {
                bool sortedNumeric = outer.kind == Kind.SORTED_NUMERIC && random.NextBoolean();
                SortedNumericDocValues sortedNumericValues = sortedNumeric ? reader.GetSortedNumericDocValues(FIELD) : null;
                NumericDocValues numericValues = sortedNumeric ? null : NewNumeric();
                DocIdSetIterator iterator = sortedNumeric ? sortedNumericValues : numericValues;
                if (iterator == null)
                {
                    continue;
                }

                int position = -1;
                if (random.NextBoolean())
                {
                    position = iterator.Advance(random.NextInt(maxDoc));
                    if (position == NO_MORE_DOCS)
                    {
                        continue;
                    }
                }

                DocRange range = RandomDocRange(Math.Max(position, 0));
                Bounds bounds = outer.regions[random.NextInt(outer.regions.Length)].NextBound();
                FixedBitSet preset = NewPresetBitSet(range);
                FixedBitSet actual = preset.Clone();
                if (sortedNumeric)
                {
                    sortedNumericValues.RangeIntoBitSet(range.fromDoc, range.toDoc, bounds.Min(), bounds.Max(), actual, range.offset);
                }
                else
                {
                    numericValues.RangeIntoBitSet(range.fromDoc, range.toDoc, bounds.Min(), bounds.Max(), actual, range.offset);
                }

                AssertMatches("rangeIntoBitSet " + bounds, range, preset, actual, doc => AnyValueIn(outer.values[ids[doc]], bounds));
            }
        }
    }
}
