using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Search;
using static J2N.DummyAssert;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Tests.Util.LuceneTestCase;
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
/// Fuzzes the bulk methods of {@link BinaryDocValues}, {@link SortedDocValues} and {@link
/// SortedSetDocValues}.
/// </summary>
internal sealed class BytesDocValuesBulkFuzz : DocValuesBulkFuzz
{
    /// <summary>
    /// The shapes of the values, which are encoded differently.
    /// </summary>
    internal enum Shape
    {
        /// <summary>
        /// Eight bytes that sort like longs from a random distribution.
        /// </summary>
        LONGS, SHORT_RANDOM, LONG_RANDOM, SHARED_PREFIX, FEW_DISTINCT, FIXED_LENGTH
    }

    private readonly IList<Func<BytesRef>> regions = new List<Func<BytesRef>>();
    // the values of each doc by id, which are empty if the doc has no value. They are in ascending
    // order and unique for sorted sets, and a single value for the other kinds
    private readonly BytesRef[][] values;

    internal BytesDocValuesBulkFuzz(Kind kind, Shape shape, ReaderWrapper readerWrapper) : base(kind, readerWrapper)
    {
        Random random = LuceneTestCase.Random();

        int maxLength = kind == Kind.BINARY ? 1024 : 300;
        regions.Add(Generator(shape, maxLength));
        if (random.NextInt(4) == 0)
        {
            Shape[] shapes = Enum.GetValues<Shape>();
            for (int i = random.NextInt(1, 3); i > 0; i--)
            {
                regions.Add(Generator(shapes[random.NextInt(shapes.Length)], maxLength));
            }
        }

        double missingProbability = new double[] { 0, 0, 0.3, 0.9 }[random.NextInt(4)];
        int maxValuesPerDoc = kind == Kind.SORTED_SET && random.NextBoolean() ? random.NextInt(2, 6) : 1;
        values = new BytesRef[numDocs][];
        for (int id = 0; id < numDocs; id++)
        {
            Func<BytesRef> region = regions[(int)((long)id * regions.Count / numDocs)];
            int numValues = random.NextDouble() < missingProbability ? 0 : random.NextInt(1, maxValuesPerDoc + 1);
            TreeSet<BytesRef> docValues = new TreeSet<BytesRef>();
            for (int i = 0; i < numValues; i++)
            {
                docValues.Add(region());
            }

            values[id] = docValues.ToArray();
        }
    }

    private static Func<BytesRef> Generator(Shape shape, int maxLength)
    {
        Random random = LuceneTestCase.Random();
        switch (shape)
        {
            case Shape.LONGS:
                {
                    RandomLongValues longs = RandomLongValues.Random(random);
                    return () =>
                    {
                        byte[] encoded = new byte[sizeof(long)];
                        LongPoint.EncodeDimension(longs.NextValue(), encoded, 0);
                        return new BytesRef(encoded);
                    };
                }
            case Shape.SHORT_RANDOM:
                return () => RandomBytes(random.NextInt(17));
            case Shape.LONG_RANDOM:
                return () => RandomBytes(random.NextInt(maxLength + 1));
            case Shape.SHARED_PREFIX:
                {
                    byte[] prefix = RandomBytes(random.NextInt(1, 41)).bytes;
                    return () =>
                    {
                        byte[] suffix = RandomBytes(random.NextInt(9)).bytes;
                        byte[] value = new byte[prefix.Length + suffix.Length];
                        Array.Copy(prefix, 0, value, 0, prefix.Length);
                        Array.Copy(suffix, 0, value, prefix.Length, suffix.Length);
                        return new BytesRef(value);
                    };
                }
            case Shape.FEW_DISTINCT:
                {
                    BytesRef[] pool = new BytesRef[random.NextInt(1, 301)];
                    for (int i = 0; i < pool.Length; i++)
                    {
                        pool[i] = RandomBytes(random.NextInt(20));
                    }

                    return () => pool[random.NextInt(pool.Length)];
                }
            case Shape.FIXED_LENGTH:
                {
                    int length = random.NextInt(1, 31);
                    return () => RandomBytes(length);
                }
            default:
                throw new InvalidOperationException();
        }
    }

    // half of the values only use a few different bytes, so that there are shared prefixes
    private static BytesRef RandomBytes(int length)
    {
        Random random = LuceneTestCase.Random();
        byte[] bytes = new byte[length];
        if (random.NextBoolean())
        {
            random.NextBytes(bytes);
        }
        else
        {
            for (int i = 0; i < length; i++)
            {
                bytes[i] = (byte)random.NextInt(4);
            }
        }

        return new BytesRef(bytes);
    }

    internal override bool HasValue(int id)
    {
        return values[id].Length > 0;
    }

    internal override void AddFields(Lucene.Document.Document doc, int id)
    {
        foreach (BytesRef value in values[id])
        {
            switch (kind)
            {
                case Kind.BINARY:
                    doc.Add(new BinaryDocValuesField(FIELD, value));
                    break;
                case Kind.SORTED:
                    doc.Add(SortedField(value));
                    break;
                case Kind.SORTED_SET:
                    {
                        doc.Add(SortedSetField(value));
                        if (LuceneTestCase.Random().NextBoolean())
                        {
                            // the same value twice is only stored once
                            doc.Add(SortedSetField(value));
                        }
                    }

                    break;
                    // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(kind.ToString());
            }
        }
    }

    private SortedDocValuesField SortedField(BytesRef value)
    {
        return skipIndex ? SortedDocValuesField.IndexedField(FIELD, value) : new SortedDocValuesField(FIELD, value);
    }

    private SortedSetDocValuesField SortedSetField(BytesRef value)
    {
        return skipIndex ? SortedSetDocValuesField.IndexedField(FIELD, value) : new SortedSetDocValuesField(FIELD, value);
    }

    internal override void ApplyUpdates(RandomIndexWriter writer)
    {
        Random random = LuceneTestCase.Random();
        if (kind != Kind.BINARY || random.NextBoolean())
        {
            return;
        }

        int numUpdates = random.NextInt(numDocs / 4 + 1);
        for (int i = 0; i < numUpdates; i++)
        {
            int id = random.NextInt(numDocs);
            if (values[id].Length == 1)
            {
                BytesRef value = regions[0]();
                values[id] = new BytesRef[] { value };
                writer.UpdateBinaryDocValue(IdTerm(id), FIELD, value);
            }
        }
    }

    internal override SegmentCheck NewSegmentCheck(LeafReader reader)
    {
        return new BytesSegmentCheck(this, reader);
    }

    private sealed class BytesSegmentCheck : SegmentCheck
    {
        // the different values of the segment in ascending order, which are the terms of the
        // dictionary of sorted doc values
        private readonly BytesRef[] distinct;
        private readonly BytesDocValuesBulkFuzz outer;

        internal BytesSegmentCheck(BytesDocValuesBulkFuzz outer, LeafReader reader) : base(outer, reader)
        {
            this.outer = outer;
            TreeSet<BytesRef> terms = new TreeSet<BytesRef>();
            foreach (int doc in docsWithValues)
            {
                terms.AddAll(DummyArrays.AsList(outer.values[ids[doc]]));
            }

            distinct = terms.ToArray();
        }

        private long OrdOf(BytesRef value)
        {
            int ord = Array.BinarySearch(distinct, value);
            AssertEquals("value is in the dictionary", true, ord >= 0);
            return ord;
        }

        // the single values of sorted set doc values are sorted doc values, which may be implemented
        // differently
        private SortedDocValues NewSorted()
        {
            switch (outer.kind)
            {
                case Kind.SORTED:
                    return reader.GetSortedDocValues(FIELD);
                case Kind.SORTED_SET:
                    {
                        SortedSetDocValues sortedSet = reader.GetSortedSetDocValues(FIELD);
                        return sortedSet == null ? null : DocValues.UnwrapSingleton(sortedSet);
                    }
                    // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(outer.kind.ToString());
            }
        }

        internal override DocIdSetIterator NewIterator()
        {
            switch (outer.kind)
            {
                case Kind.BINARY:
                    return reader.GetBinaryDocValues(FIELD);
                case Kind.SORTED:
                    return reader.GetSortedDocValues(FIELD);
                case Kind.SORTED_SET:
                    {
                        SortedDocValues singleton = LuceneTestCase.Random().NextBoolean() ? NewSorted() : null;
                        return singleton != null ? singleton : reader.GetSortedSetDocValues(FIELD);
                    }
                    // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(outer.kind.ToString());
            }
        }

        internal override void CheckExtras()
        {
            switch (outer.kind)
            {
                case Kind.BINARY:
                    CheckBulkValues();
                    break;
                case Kind.SORTED:
                    CheckOrdinalRangeIntoBitSet();
                    break;
                case Kind.SORTED_SET:
                    CheckOrdinalRangeIntoBitSet();
                    break;
                    // $CASES-OMITTED$
                default:
                    throw new InvalidOperationException(outer.kind.ToString());
            }
        }

        // reads the values of some docs at once, with offsets in the arrays of docs and values
        private void CheckBulkValues()
        {
            for (int round = 0; round < 3; round++)
            {
                BinaryDocValues binary = reader.GetBinaryDocValues(FIELD);
                if (binary == null)
                {
                    return;
                }

                Batch batch = RandomBatch();
                BytesRef[] actual = new BytesRef[batch.valuesOffset + batch.size];
                binary.BinaryValues(batch.size, batch.docs, batch.docsOffset, actual, batch.valuesOffset);
                for (int i = 0; i < batch.size; i++)
                {
                    int doc = batch.docs[batch.docsOffset + i];
                    if (IsLive(doc))
                    {
                        BytesRef expected = outer.HasValue(ids[doc]) ? outer.values[ids[doc]][0] : null;
                        AssertEquals("bulk value of doc " + doc, expected, actual[batch.valuesOffset + i]);
                    }
                }
            }
        }

        // fills bit sets with the docs that have an ordinal in a range, from an iterator that is not
        // positioned, or that is positioned before the range
        private void CheckOrdinalRangeIntoBitSet()
        {
            Random random = LuceneTestCase.Random();
            for (int round = 0; round < 5; round++)
            {
                SortedDocValues sorted = NewSorted();
                if (sorted == null)
                {
                    return;
                }

                int position = -1;
                if (random.NextBoolean())
                {
                    position = sorted.Advance(random.NextInt(maxDoc));
                    if (position == NO_MORE_DOCS)
                    {
                        continue;
                    }
                }

                DocRange range = RandomDocRange(Math.Max(position, 0));
                long ordA = random.NextInt(distinct.Length + 1);
                long ordB = random.NextInt(distinct.Length + 1);
                long minOrd = Math.Min(ordA, ordB);
                long maxOrd = Math.Max(ordA, ordB);
                FixedBitSet preset = NewPresetBitSet(range);
                FixedBitSet actual = preset.Clone();
                sorted.OrdinalRangeIntoBitSet(range.fromDoc, range.toDoc, minOrd, maxOrd, actual, range.offset);
                AssertMatches("ordinalRangeIntoBitSet [" + minOrd + ", " + maxOrd + "]", range, preset, actual, doc =>
                {
                    long ord = OrdOf(outer.values[ids[doc]][0]);
                    return minOrd <= ord && ord <= maxOrd;
                });
            }
        }
    }
}
