using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.JUnitAssert;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Tests.Util.RandomLongValues;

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
        int maxValuesPerDoc = kind == Kind.SortedNumeric && random.NextBoolean() ? random.NextInt(2, 8) : 1;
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

            Arrays.Sort(values[id]);
        }
    }

    internal override bool HasValue(int id)
    {
        return values[id].Length > 0;
    }

    internal override void AddFields(Document doc, int id)
    {
        foreach (long value in values[id])
        {
            doc.Add(kind switch
            {
                Kind.Numeric => skipIndex ? NumericDocValuesField.IndexedField(FieldName, value) : new NumericDocValuesField(FieldName, value),
                Kind.SortedNumeric => skipIndex ? SortedNumericDocValuesField.IndexedField(FieldName, value) : new SortedNumericDocValuesField(FieldName, value),
                // $CASES-OMITTED$
                _ => throw new InvalidOperationException(kind.Name())
            });
        }
    }

    // updates are only checked against the model, so they are not combined with a skip index
    internal override void ApplyUpdates(RandomIndexWriter writer)
    {
        Random random = LuceneTestCase.Random();
        if (kind != Kind.Numeric || skipIndex || random.NextBoolean())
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
                writer.UpdateNumericDocValue(IdTerm(id), FieldName, values[id][0]);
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
        private new readonly NumericDocValuesBulkFuzz outer;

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
                case Kind.Numeric:
                    return reader.GetNumericDocValues(FieldName);
                case Kind.SortedNumeric:
                    {
                        SortedNumericDocValues sortedNumeric = reader.GetSortedNumericDocValues(FieldName);
                        return sortedNumeric == null ? null : DocValues.UnwrapSingleton(sortedNumeric);
                    }
                // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(outer.kind.Name());
            }
        }

        internal override DocIdSetIterator NewIterator()
        {
            if (outer.kind == Kind.SortedNumeric && LuceneTestCase.Random().NextBoolean())
            {
                return reader.GetSortedNumericDocValues(FieldName);
            }

            NumericDocValues numeric = NewNumeric();
            return numeric != null ? numeric : outer.kind == Kind.Numeric ? null : reader.GetSortedNumericDocValues(FieldName);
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
                bool sortedNumeric = outer.kind == Kind.SortedNumeric && random.NextBoolean();
                SortedNumericDocValues sortedNumericValues = sortedNumeric ? reader.GetSortedNumericDocValues(FieldName) : null;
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
                    if (position == NoMoreDocs)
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
