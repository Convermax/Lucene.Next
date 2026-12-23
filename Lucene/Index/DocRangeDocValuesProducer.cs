using Lucene.Codecs;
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
/// <summary>
/// A doc values producer whose iterators cover only {@code [start, end)} of the segment.
///
/// <p>Marking the other documents deleted is not enough to keep a merge from reading them. A merge
/// walks each field's values with {@link DocValuesIterator#nextDoc()} and drops whatever the
/// document map sends to {@code -1}, so the values are decoded first and discarded afterwards; an
/// output of a partitioned merge that wants a twentieth of the segment still pays for all of it, and
/// k outputs pay k times over. Seeking to the range and stopping at its end turns that back into one
/// read of the whole segment shared between the outputs.
///
/// <p>Only the iteration is restricted. The value space -- the term dictionary behind a sorted field
/// and the ordinals into it -- is left whole, because a merge builds its ordinal map from it and
/// expects the same dictionary a full reader would have shown.
///
/// <p>The five kinds of doc values differ only in the values they hand back, and not at all in how
/// they are iterated, so each one below is Lucene's plain filter for its kind with the iteration
/// taken over by a shared {@link RangeCursor}.
/// </summary>
internal sealed class DocRangeDocValuesProducer : DocValuesProducer
{
    private readonly DocValuesProducer @in;
    private readonly int start;
    private readonly int end;

    internal DocRangeDocValuesProducer(DocValuesProducer @in, int start, int end)
    {
        this.@in = @in;
        this.start = start;
        this.end = end;
    }

    /// <summary>
    /// Iteration restricted to {@code [start, end)}, over any kind of doc values.
    /// </summary>
    private sealed class RangeCursor
    {
        private readonly DocValuesIterator values;
        private readonly int start;
        private readonly int end;
        private int doc = -1;

        internal RangeCursor(DocValuesIterator values, int start, int end)
        {
            this.values = values;
            this.start = start;
            this.end = end;
        }

        internal int DocID()
        {
            return doc;
        }

        internal int NextDoc()
        {
            // advanceExact() may have left the cursor past the range without moving the values it wraps,
            // so stop here rather than stepping an iterator that is still behind us.
            if (doc >= end)
            {
                return doc = DocValuesIterator.NO_MORE_DOCS;
            }
            // The first call seeks to the range; the rest walk inside it. Reaching its end is the end of
            // the iteration, not a step to the next document.
            return doc = Clamp(doc < start ? values.Advance(start) : values.NextDoc());
        }

        internal int Advance(int target)
        {
            return doc = Clamp(values.Advance(Math.Max(target, start)));
        }

        internal bool AdvanceExact(int target)
        {
            doc = target;
            return target >= start && target < end && values.AdvanceExact(target);
        }

        private int Clamp(int doc)
        {
            return doc >= end ? DocValuesIterator.NO_MORE_DOCS : doc;
        }
    }

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        NumericDocValues values = @in.GetNumeric(field);
        if (values == null)
        {
            return null;
        }

        return new AnonymousFilterNumericDocValues(this, values);
    }

    private sealed class AnonymousFilterNumericDocValues(DocRangeDocValuesProducer pclass, NumericDocValues values) : FilterNumericDocValues(values)
    {
        internal readonly RangeCursor cursor = new RangeCursor(values, pclass.start, pclass.end);

        public override int DocID()
        {
            return cursor.DocID();
        }

        public override int NextDoc()
        {
            return cursor.NextDoc();
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        BinaryDocValues values = @in.GetBinary(field);
        if (values == null)
        {
            return null;
        }

        return new AnonymousFilterBinaryDocValues(this, values);
    }

    private sealed class AnonymousFilterBinaryDocValues(DocRangeDocValuesProducer pclass, BinaryDocValues values) : FilterBinaryDocValues(values)
    {
        internal readonly RangeCursor cursor = new RangeCursor(values, pclass.start, pclass.end);

        public override int DocID()
        {
            return cursor.DocID();
        }

        public override int NextDoc()
        {
            return cursor.NextDoc();
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        SortedDocValues values = @in.GetSorted(field);
        if (values == null)
        {
            return null;
        }

        return new AnonymousFilterSortedDocValues(this, values);
    }

    private sealed class AnonymousFilterSortedDocValues(DocRangeDocValuesProducer pclass, SortedDocValues values) : FilterSortedDocValues(values)
    {
        internal readonly RangeCursor cursor = new RangeCursor(values, pclass.start, pclass.end);

        public override int DocID()
        {
            return cursor.DocID();
        }

        public override int NextDoc()
        {
            return cursor.NextDoc();
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        SortedNumericDocValues values = @in.GetSortedNumeric(field);
        if (values == null)
        {
            return null;
        }

        return new AnonymousFilterSortedNumericDocValues(this, values);
    }

    private sealed class AnonymousFilterSortedNumericDocValues(DocRangeDocValuesProducer pclass, SortedNumericDocValues values) : FilterSortedNumericDocValues(values)
    {
        internal readonly RangeCursor cursor = new RangeCursor(values, pclass.start, pclass.end);

        public override int DocID()
        {
            return cursor.DocID();
        }

        public override int NextDoc()
        {
            return cursor.NextDoc();
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        SortedSetDocValues values = @in.GetSortedSet(field);
        if (values == null)
        {
            return null;
        }

        return new AnonymousFilterSortedSetDocValues(this, values);
    }

    private sealed class AnonymousFilterSortedSetDocValues(DocRangeDocValuesProducer pclass, SortedSetDocValues values) : FilterSortedSetDocValues(values)
    {
        internal readonly RangeCursor cursor = new RangeCursor(values, pclass.start, pclass.end);

        public override int DocID()
        {
            return cursor.DocID();
        }

        public override int NextDoc()
        {
            return cursor.NextDoc();
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        // Left alone: a skipper only ever narrows what a caller has to look at, so restricting it would
        // save nothing that the iterators above have not already saved.
        return @in.GetSkipper(field);
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        @in.CheckIntegrity(merge);
    }

    public override void Dispose()
    {
        @in.Dispose();
    }
}
