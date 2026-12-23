using Lucene.Index;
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

namespace Lucene.Search;

public partial class FieldValueHitQueue
{
    /// <summary>
    /// Extension of ScoreDoc to also store the {@link FieldComparator} slot.
    /// </summary>
    public class Entry : ScoreDoc
    {
        public int slot;
        public Entry(int slot, int doc) : base(doc, float.NaN)
        {
            this.slot = slot;
        }

        public override string ToString()
        {
            return "slot:" + slot + " " + base.ToString();
        }
    }

    internal class EntryLessThan /*: LessThan<Entry>*/
    {
        // All these are required by this class's API - need to return arrays.
        // Therefore, even in the case of a single comparator, store an array
        // anyway.
        public readonly FieldComparator[] comparators;
        internal readonly int[] reverseMul;
        public EntryLessThan(FieldComparator[] comparators, int[] reverseMul)
        {
            if (Asserts.Enabled && !(comparators.Length == reverseMul.Length))
                throw new InvalidOperationException("comparators.length==reverseMul.length");
            this.comparators = comparators;
            this.reverseMul = reverseMul;
        }

        public virtual bool LessThan(Entry hitA, Entry hitB)
        {
            if (Asserts.Enabled && !(hitA != hitB))
                throw new InvalidOperationException("hitA!=hitB");
            if (Asserts.Enabled && !(hitA.slot != hitB.slot))
                throw new InvalidOperationException("hitA.slot!=hitB.slot");
            int numComparators = comparators.Length;
            for (int i = 0; i < numComparators; ++i)
            {
                int c = reverseMul[i] * comparators[i].Compare(hitA.slot, hitB.slot);
                if (c != 0)
                {
                    // Short circuit
                    return c > 0;
                }
            }

            // avoid random sort order that could lead to duplicates (bug #31241):
            return hitA.doc > hitB.doc;
        }
    }

    // optimisation for the case when there's only one comparator
    internal class OneComparatorEntryLessThan : EntryLessThan
    {
        private readonly int oneReverseMul;
        private readonly FieldComparator oneComparator;
        internal OneComparatorEntryLessThan(FieldComparator[] comparators, int[] reverseMul) : base(comparators, reverseMul)
        {
            if (Asserts.Enabled && !(comparators.Length == 1))
                throw new InvalidOperationException("comparators.length==1");
            oneComparator = comparators[0];
            oneReverseMul = reverseMul[0];
        }

        public override bool LessThan(Entry hitA, Entry hitB)
        {
            if (Asserts.Enabled && !(hitA != hitB))
                throw new InvalidOperationException("hitA!=hitB");
            if (Asserts.Enabled && !(hitA.slot != hitB.slot))
                throw new InvalidOperationException("hitA.slot!=hitB.slot");
            int c = oneReverseMul * oneComparator.Compare(hitA.slot, hitB.slot);
            if (c != 0)
            {
                return c > 0;
            }

            // avoid random sort order that could lead to duplicates (bug #31241):
            return hitA.doc > hitB.doc;
        }
    }
}
public partial class FieldValueHitQueue<T> : PriorityQueue<T>
        where T : FieldValueHitQueue.Entry
{
    /// <summary>
    /// Stores the sort criteria being used.
    /// </summary>
    private readonly SortField[] fields;
    private readonly FieldValueHitQueue.EntryLessThan lessThan;
    // prevent instantiation and extension.
    private FieldValueHitQueue(SortField[] fields, int size, FieldValueHitQueue.EntryLessThan lessThan) : base(size,lessThan.LessThan)
    {
        // When we get here, fields.length is guaranteed to be > 0, therefore no
        // need to check it again.
        this.fields = fields;
        this.lessThan = lessThan;
    }

    /// <summary>
    /// Creates a hit queue sorted by the given list of fields.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>.
    /// </summary>
    /// <param name = "fields">SortField array we are sorting by in priority order (highest priority first);
    ///     cannot be <code>null</code> or empty</param>
    /// <param name = "size">The number of hits to retain. Must be greater than zero.</param>
    public static FieldValueHitQueue<T> Create<T>(SortField[] fields, int size)
        where T : FieldValueHitQueue.Entry
    {
        if (fields.Length == 0)
        {
            throw new ArgumentException("Sort must contain at least one field");
        }

        int numComparators = fields.Length;
        FieldComparator[] comparators = new FieldComparator[numComparators];
        int[] reverseMul = new int[numComparators];
        for (int i = 0; i < numComparators; ++i)
        {
            SortField field = fields[i];
            reverseMul[i] = field.reverse ? -1 : 1;
            comparators[i] = field.GetComparator(size, i == 0 ? (numComparators > 1 ? Pruning.GREATER_THAN : Pruning.GREATER_THAN_OR_EQUAL_TO) : Pruning.NONE);
        }

        return new FieldValueHitQueue<T>(fields, size, fields.Length == 1 ? new FieldValueHitQueue.OneComparatorEntryLessThan(comparators, reverseMul) : new FieldValueHitQueue.EntryLessThan(comparators, reverseMul));
    }

    public virtual FieldComparator[] GetComparators()
    {
        return lessThan.comparators;
    }

    public virtual int[] GetReverseMul()
    {
        return lessThan.reverseMul;
    }

    /// <summary>
    /// Returns a single {@link LeafFieldComparator} over all the sort fields. If the segment's index
    /// sort starts with the search sort, the comparator terminates collection once the queue is full
    /// of competitive hits and the hits threshold has been reached.
    /// </summary>
    /// <param name = "paging">whether a top value has been set on the comparators</param>
    internal virtual LeafFieldComparator GetLeafComparator(LeafReaderContext context, bool paging)
    {
        LeafFieldComparator[] leafComparators = GetComparators(context);
        int[] reverseMuls = GetReverseMul();
        LeafFieldComparator comparator;
        int reverseMul;
        if (leafComparators.Length == 1)
        {
            comparator = leafComparators[0];
            reverseMul = reverseMuls[0];
        }
        else
        {
            comparator = new MultiLeafFieldComparator(leafComparators, reverseMuls);
            reverseMul = 1;
        }

        if (CanEarlyTerminate(fields, context.Reader()))
        {
            comparator = new IndexSortedLeafFieldComparator(comparator, reverseMul, paging);
        }

        return comparator;
    }

    /// <summary>
    /// Whether docs in the segment are visited in the order of the search sort: the first search sort
    /// is {@code _doc}, or the search sort is a prefix of the segment's index sort. Index sort fields
    /// that have no effect in this segment are ignored. Segments with document blocks only terminate
    /// early for {@code _doc}.
    /// </summary>
    internal static bool CanEarlyTerminate(SortField[] searchSort, LeafReader reader)
    {
        if (reader.GetMetaData().hasBlocks)
        {
            // index sorting only orders parent documents, so child documents break the index sort order
            return SortField.FIELD_DOC.Equals(Unwrap(searchSort[0]));
        }

        if (CanEarlyTerminate(new Sort(searchSort), reader.GetMetaData().sort))
        {
            return true;
        }
        // leading index sort fields may be no-ops in this segment, in which case docs are ordered by
        // the remaining ones
        int primary = Sort.PrimarySortFieldIndex(reader);
        return primary > 0 && IsPrefix(searchSort, reader.GetMetaData().sort.GetSort(), primary);
    }

    /// <summary>
    /// Whether the first search sort is {@code _doc}, or the search sort is a prefix of the index
    /// sort, which may be null.
    /// </summary>
    internal static bool CanEarlyTerminate(Sort searchSort, Sort indexSort)
    {
        SortField[] searchFields = searchSort.GetSort();
        if (SortField.FIELD_DOC.Equals(Unwrap(searchFields[0])))
        {
            return true;
        }

        return indexSort != null && IsPrefix(searchFields, indexSort.GetSort(), 0);
    }

    private static bool IsPrefix(SortField[] searchSort, SortField[] indexSort, int offset)
    {
        if (searchSort.Length > indexSort.Length - offset)
        {
            return false;
        }

        for (int i = 0; i < searchSort.Length; i++)
        {
            if (Unwrap(searchSort[i]).Equals(indexSort[offset + i]) == false)
            {
                return false;
            }
        }

        return true;
    }

    // Disabling pruning on indexed data does not change the order docs are visited in
    private static SortField Unwrap(SortField sortField)
    {
        return sortField is NonPruningSortField np ? np.GetDelegate() : sortField;
    }

    public virtual LeafFieldComparator[] GetComparators(LeafReaderContext context)
    {
        LeafFieldComparator[] comparators = new LeafFieldComparator[lessThan.comparators.Length];
        for (int i = 0; i < comparators.Length; ++i)
        {
            comparators[i] = lessThan.comparators[i].GetLeafComparator(context);
        }

        return comparators;
    }

    /// <summary>
    /// Given a queue Entry, creates a corresponding FieldDoc that contains the values used to sort the
    /// given document. These values are not the raw values out of the index, but the internal
    /// representation of them. This is so the given search hit can be collated by a MultiSearcher with
    /// other search hits.
    /// </summary>
    /// <param name = "entry">The Entry used to create a FieldDoc</param>
    /// <returns>The newly created FieldDoc</returns>
    /// <remarks>@seeIndexSearcher#search(Query,int,Sort)</remarks>
    internal virtual FieldDoc FillFields(FieldValueHitQueue.Entry entry)
    {
        int n = lessThan.comparators.Length;
        object[] fields = new object[n];
        for (int i = 0; i < n; ++i)
        {
            fields[i] = lessThan.comparators[i].ObjValue(entry.slot);
        }

        // if (maxscore > 1.0f) doc.score /= maxscore;   // normalize scores
        return new FieldDoc(entry.doc, entry.score, fields);
    }

    /// <summary>
    /// Returns the SortFields being used by this hit queue.
    /// </summary>
    internal virtual SortField[] GetFields()
    {
        return fields;
    }
}
