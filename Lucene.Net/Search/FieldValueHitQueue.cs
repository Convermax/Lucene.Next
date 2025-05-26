using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
public abstract class FieldValueHitQueue<T> : PriorityQueue<T>
{
    /// <summary>
    /// Extension of ScoreDoc to also store the {@link FieldComparator} slot.
    /// </summary>
    public class Entry : ScoreDoc
    {
        public int slot;
        public Entry(int slot, int doc) : base(doc, Float.NaN)
        {
            this.slot = slot;
        }

        public override string ToString()
        {
            return "slot:" + slot + " " + base.ToString();
        }
    }

    /// <summary>
    /// An implementation of {@link FieldValueHitQueue} which is optimized in case there is just one
    /// comparator.
    /// </summary>
    private sealed class OneComparatorFieldValueHitQueue<T> : FieldValueHitQueue<T>
    {
        private readonly int oneReverseMul;
        private readonly FieldComparator<object> oneComparator;
        public OneComparatorFieldValueHitQueue(SortField[] fields, int size) : base(fields, size)
        {
            if (!(fields.Length == 1))
                Debug.Fail("fields.length==1");
            oneComparator = comparators[0];
            oneReverseMul = reverseMul[0];
        }

        /// <summary>
        /// Returns whether <code>hitA</code> is less relevant than <code>hitB</code>.
        /// </summary>
        /// <param name = "hitA">Entry</param>
        /// <param name = "hitB">Entry</param>
        /// <returns><code>true</code> if document <code>hitA</code> should be sorted after document
        ///     <code>hitB</code>.</returns>
        protected override bool LessThan(Entry hitA, Entry hitB)
        {
            if (!(hitA != hitB))
                Debug.Fail("hitA!=hitB");
            if (!(hitA.slot != hitB.slot))
                Debug.Fail("hitA.slot!=hitB.slot");
            int c = oneReverseMul * oneComparator.Compare(hitA.slot, hitB.slot);
            if (c != 0)
            {
                return c > 0;
            }

            // avoid random sort order that could lead to duplicates (bug #31241):
            return hitA.doc > hitB.doc;
        }

        public override bool LessThan(T a, T b)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// An implementation of {@link FieldValueHitQueue} which is optimized in case there is more than
    /// one comparator.
    /// </summary>
    private sealed class MultiComparatorsFieldValueHitQueue<T> : FieldValueHitQueue<T>
    {
        public MultiComparatorsFieldValueHitQueue(SortField[] fields, int size) : base(fields, size)
        {
        }

        protected override bool LessThan(Entry hitA, Entry hitB)
        {
            if (!(hitA != hitB))
                Debug.Fail("hitA!=hitB");
            if (!(hitA.slot != hitB.slot))
                Debug.Fail("hitA.slot!=hitB.slot");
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

        public override bool LessThan(T a, T b)
        {
            throw new NotImplementedException();
        }
    }

    // prevent instantiation and extension.
    private FieldValueHitQueue(SortField[] fields, int size) : base(size)
    {
        // When we get here, fields.length is guaranteed to be > 0, therefore no
        // need to check it again.
        // All these are required by this class's API - need to return arrays.
        // Therefore, even in the case of a single comparator, create an array
        // anyway.
        this.fields = fields;
        int numComparators = fields.Length;
        comparators = new FieldComparator<object>[numComparators];
        reverseMul = new int[numComparators];
        for (int i = 0; i < numComparators; ++i)
        {
            SortField field = fields[i];
            reverseMul[i] = field.reverse ? -1 : 1;
            comparators[i] = field.GetComparator(size, i == 0 ? (numComparators > 1 ? Pruning.GREATER_THAN : Pruning.GREATER_THAN_OR_EQUAL_TO) : Pruning.NONE);
        }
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

        if (fields.Length == 1)
        {
            return new OneComparatorFieldValueHitQueue(fields, size);
        }
        else
        {
            return new MultiComparatorsFieldValueHitQueue(fields, size);
        }
    }

    public virtual FieldComparator<object>[] GetComparators()
    {
        return comparators;
    }

    public virtual int[] GetReverseMul()
    {
        return reverseMul;
    }

    public virtual LeafFieldComparator[] GetComparators(LeafReaderContext context)
    {
        LeafFieldComparator[] comparators = new LeafFieldComparator[this.comparators.Length];
        for (int i = 0; i < comparators.Length; ++i)
        {
            comparators[i] = this.comparators[i].GetLeafComparator(context);
        }

        return comparators;
    }

    /// <summary>
    /// Stores the sort criteria being used.
    /// </summary>
    protected readonly SortField[] fields;
    protected readonly FieldComparator<object>[] comparators;
    protected readonly int[] reverseMul;
    protected abstract virtual bool LessThan(Entry a, Entry b);
    /// <summary>
    /// Given a queue Entry, creates a corresponding FieldDoc that contains the values used to sort the
    /// given document. These values are not the raw values out of the index, but the internal
    /// representation of them. This is so the given search hit can be collated by a MultiSearcher with
    /// other search hits.
    /// </summary>
    /// <param name = "entry">The Entry used to create a FieldDoc</param>
    /// <returns>The newly created FieldDoc</returns>
    /// <remarks>@seeIndexSearcher#search(Query,int,Sort)</remarks>
    internal virtual FieldDoc FillFields(Entry entry)
    {
        int n = comparators.Length;
        object[] fields = new object[n];
        for (int i = 0; i < n; ++i)
        {
            fields[i] = comparators[i].Value(entry.slot);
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