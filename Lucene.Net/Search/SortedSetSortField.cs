using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Comparators;
using Org.Apache.Lucene.Store;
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
public class SortedSetSortField : SortField
{
    private readonly SortedSetSelector.Type selector;
    /// <summary>
    /// Creates a sort, possibly in reverse, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortedSetSortField(string field, bool reverse) : this(field, reverse, SortedSetSelector.Type.MIN)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.
    ///     <p>NOTE: selectors other than {@link SortedSetSelector.Type#MIN} require optional codec
    ///     support.</param>
    public SortedSetSortField(string field, bool reverse, SortedSetSelector.Type selector) : base(field, SortField.Type.CUSTOM, reverse)
    {
        if (selector == null)
        {
            throw new NullReferenceException();
        }

        this.selector = selector;
    }

    /// <summary>
    /// A SortFieldProvider for this sort
    /// </summary>
    public sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string NAME = "SortedSetSortField";
        /// <summary>
        /// Creates a new Provider
        /// </summary>
        public Provider() : base(NAME)
        {
        }

        public override SortField ReadSortField(Org.Apache.Lucene.Store.DataInput @in)
        {
            SortField sf = new SortedSetSortField(@in.ReadString(), @in.ReadInt() == 1, ReadSelectorType(@in));
            int missingValue = @in.ReadInt();
            if (missingValue == 1)
            {
                sf.SetMissingValue(SortField.STRING_FIRST);
            }
            else if (missingValue == 2)
            {
                sf.SetMissingValue(SortField.STRING_LAST);
            }

            return sf;
        }

        public override void WriteSortField(SortField sf, Org.Apache.Lucene.Store.DataOutput @out)
        {
            if (!(sf is SortedSetSortField))
                Debug.Fail("sfisSortedSetSortField");
            ((SortedSetSortField)(sf)).Serialize(@out);
        }
    }

    private static SortedSetSelector.Type ReadSelectorType(Org.Apache.Lucene.Store.DataInput @in)
    {
        int type = @in.ReadInt();
        if (type >= SortedSetSelector.Type.Values().length)
        {
            throw new ArgumentException("Cannot deserialize SortedSetSortField: unknown selector type " + type);
        }

        return SortedSetSelector.Type.Values()[type];
    }

    private void Serialize(Org.Apache.Lucene.Store.DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteInt(reverse ? 1 : 0);
        @out.WriteInt(selector.Ordinal());
        if (missingValue == SortField.STRING_FIRST)
        {
            @out.WriteInt(1);
        }
        else if (missingValue == SortField.STRING_LAST)
        {
            @out.WriteInt(2);
        }
        else
        {
            @out.WriteInt(0);
        }
    }

    /// <summary>
    /// Returns the selector in use for this sort
    /// </summary>
    public virtual SortedSetSelector.Type GetSelector()
    {
        return selector;
    }

    public override int GetHashCode()
    {
        return 31 * base.GetHashCode() + selector.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        SortedSetSortField other = (SortedSetSortField)(obj);
        if (selector != other.selector)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<sortedset" + ": \"").Append(GetField()).Append("\">");
        if (GetReverse())
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        buffer.Append(" selector=");
        buffer.Append(selector);
        return buffer.ToString();
    }

    /// <summary>
    /// Set how missing values (the empty set) are sorted.
    /// 
    /// <p>Note that this must be {@link #STRING_FIRST} or {@link #STRING_LAST}.
    /// </summary>
    public override void SetMissingValue(object missingValue)
    {
        if (missingValue != STRING_FIRST && missingValue != STRING_LAST)
        {
            throw new ArgumentException("For SORTED_SET type, missing value must be either STRING_FIRST or STRING_LAST");
        }

        this.missingValue = missingValue;
    }

    public override FieldComparator<object> GetComparator(int numHits, Pruning pruning)
    {
        Pruning finalPruning = GetOptimizeSortWithIndexedData() ? pruning : Pruning.NONE;
        return new AnonymousTermOrdValComparator(numHits, GetField(), missingValue == STRING_LAST, reverse, finalPruning, this);
    }

    private sealed class AnonymousTermOrdValComparator : TermOrdValComparator
    {
        protected override SortedDocValues GetSortedDocValues(LeafReaderContext context, string field)
        {
            return SortedSetSelector.Wrap(DocValues.GetSortedSet(context.Reader(), field), this.pclass.selector);
        }

        private readonly int numHits;
        private readonly string field;
        private readonly bool sortMissingLast;
        private readonly bool reverse;
        private readonly Org.Apache.Lucene.Search.Pruning finalPruning;
        private readonly SortedSetSortField pclass;
        public AnonymousTermOrdValComparator(int numHits, string field, bool sortMissingLast, bool reverse, Org.Apache.Lucene.Search.Pruning finalPruning, SortedSetSortField pclass) : base(numHits, field, sortMissingLast, reverse, finalPruning)
        {
            this.numHits = numHits;
            this.reverse = reverse;
            this.finalPruning = finalPruning;
            this.pclass = pclass;
        }
    }

    private SortedDocValues GetValues(LeafReader reader)
    {
        return SortedSetSelector.Wrap(DocValues.GetSortedSet(reader, GetField()), selector);
    }

    public override Org.Apache.Lucene.Index.IndexSorter GetIndexSorter()
    {
        return new IndexSorter.StringSorter(Provider.NAME, missingValue, reverse, this.GetValues());
    }
}