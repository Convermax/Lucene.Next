using Lucene.Index;
using Lucene.Search.Comparators;
using static Lucene.Search.SortField.Type;
using Lucene.Store;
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
using static Lucene.Search.Comparators.DoubleComparator;
using static Lucene.Search.Comparators.IntComparator;
using static Lucene.Search.Comparators.LongComparator;
using static Lucene.Search.Comparators.FloatComparator;
using FloatComparator = Lucene.Search.Comparators.FloatComparator;

namespace Lucene.Search;
public class SortedNumericSortField : SortField
{
    private readonly SortedNumericSelector.Type selector;
    private readonly SortField.Type type;
    /// <summary>
    /// Creates a sort, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    public SortedNumericSortField(string field, SortField.Type type) : this(field, type, false)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortedNumericSortField(string field, SortField.Type type, bool reverse) : this(field, type, reverse, SortedNumericSelector.Type.MIN, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public SortedNumericSortField(string field, SortField.Type type, bool reverse, SortedNumericSelector.Type selector) : this(field, type, reverse, selector, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name = "missingValue">the sort value to use for documents with no value in the field</param>
    public SortedNumericSortField(string field, SortField.Type type, bool reverse, SortedNumericSelector.Type selector, object missingValue) : base(field, SortField.Type.CUSTOM, reverse, missingValue)
    {
        if (selector == null)
        {
            throw new NullReferenceException();
        }

        if (type == null)
        {
            throw new NullReferenceException();
        }

        this.selector = selector;
        this.type = type;
    }

    /// <summary>
    /// A SortFieldProvider for this sort field
    /// </summary>
    public sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string NAME = "SortedNumericSortField";
        /// <summary>
        /// Creates a new Provider
        /// </summary>
        public Provider() : base(NAME)
        {
        }

        public override SortField ReadSortField(Lucene.Store.DataInput @in)
        {
            string field = @in.ReadString();
            Type type = ReadType(@in);
            bool reverse = @in.ReadInt() == 1;
            SortedNumericSelector.Type selectorType = ReadSelectorType(@in);
            if (@in.ReadInt() == 1)
            {
                return type switch
                {
                    INT => new SortedNumericSortField(field, type, reverse, selectorType, @in.ReadInt()),
                    LONG => new SortedNumericSortField(field, type, reverse, selectorType, @in.ReadLong()),
                    FLOAT => new SortedNumericSortField(field, type, reverse, selectorType, NumericUtils.SortableIntToFloat(@in.ReadInt())),
                    DOUBLE => new SortedNumericSortField(field, type, reverse, selectorType, NumericUtils.SortableLongToDouble(@in.ReadLong())),
                    _ => throw new InvalidOperationException("Can't deserialize SortedNumericSortField - unsupported type " + type)
                };
            }

            return new SortedNumericSortField(field, type, reverse, selectorType, null);
        }

        public override void WriteSortField(SortField sf, Lucene.Store.DataOutput @out)
        {
            if (!(sf is SortedNumericSortField))
                throw new InvalidOperationException("sfisSortedNumericSortField");
            ((SortedNumericSortField)(sf)).Serialize(@out);
        }
    }

    private static SortedNumericSelector.Type ReadSelectorType(Lucene.Store.DataInput @in)
    {
        int selectorType = @in.ReadInt();
        if (selectorType >= Enum.GetValues<SortedNumericSelector.Type>().Length)
        {
            throw new ArgumentException("Can't deserialize SortedNumericSortField - unknown selector type " + selectorType);
        }

        return Enum.GetValues<SortedNumericSelector.Type>()[selectorType];
    }

    private void Serialize(Lucene.Store.DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteString(type.ToString());
        @out.WriteInt(reverse ? 1 : 0);
        @out.WriteInt(selector.Ordinal());
        if (missingValue == null)
        {
            @out.WriteInt(0);
        }
        else
        {
            @out.WriteInt(1);
            // oh for switch expressions...
            switch (type)
            {
                case SortField.Type.INT:
                    @out.WriteInt((int)(missingValue));
                    break;
                case SortField.Type.LONG:
                    @out.WriteLong((long)(missingValue));
                    break;
                case SortField.Type.FLOAT:
                    @out.WriteInt(NumericUtils.FloatToSortableInt((float)(missingValue)));
                    break;
                case SortField.Type.DOUBLE:
                    @out.WriteLong(NumericUtils.DoubleToSortableLong((double)(missingValue)));
                    break;
                case SortField.Type.CUSTOM:
                case SortField.Type.DOC:
                case SortField.Type.REWRITEABLE:
                case SortField.Type.STRING_VAL:
                case SortField.Type.SCORE:
                case SortField.Type.STRING:
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }
    }

    /// <summary>
    /// Returns the numeric type in use for this sort
    /// </summary>
    public virtual SortField.Type GetNumericType()
    {
        return type;
    }

    /// <summary>
    /// Returns the selector in use for this sort
    /// </summary>
    public virtual SortedNumericSelector.Type GetSelector()
    {
        return selector;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + selector.GetHashCode();
        result = prime * result + type.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        SortedNumericSortField other = (SortedNumericSortField)(obj);
        if (selector != other.selector)
            return false;
        if (type != other.type)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<sortednumeric" + ": \"").Append(GetField()).Append("\">");
        if (GetReverse())
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        buffer.Append(" selector=");
        buffer.Append(selector);
        buffer.Append(" type=");
        buffer.Append(type);
        return buffer.ToString();
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        FieldComparator fieldComparator;
        // we can use sort optimization with points if selector is MIN or MAX,
        // because we can still build successful iterator over points in this case.
        bool isMinOrMax = selector == SortedNumericSelector.Type.MAX || selector == SortedNumericSelector.Type.MIN;
        switch (type)
        {
            case SortField.Type.INT:
                fieldComparator = new AnonymousIntComparator(numHits, GetField(), (int?)(missingValue), reverse, isMinOrMax ? pruning : Pruning.NONE, this);
                break;
            case SortField.Type.FLOAT:
                fieldComparator = new AnonymousFloatComparator(numHits, GetField(), (float?)(missingValue), reverse, isMinOrMax ? pruning : Pruning.NONE, this);
                break;
            case SortField.Type.LONG:
                fieldComparator = new AnonymousLongComparator(numHits, GetField(), (long?)(missingValue), reverse, isMinOrMax ? pruning : Pruning.NONE, this);
                break;
            case SortField.Type.DOUBLE:
                fieldComparator = new AnonymousDoubleComparator(numHits, GetField(), (double?)(missingValue), reverse, isMinOrMax ? pruning : Pruning.NONE, this);
                break;
            case SortField.Type.CUSTOM:
            case SortField.Type.DOC:
            case SortField.Type.REWRITEABLE:
            case SortField.Type.STRING_VAL:
            case SortField.Type.SCORE:
            case SortField.Type.STRING:
            default:
                throw new InvalidOperationException();
                break;
        }

        if (GetOptimizeSortWithIndexedData() == false)
        {
            fieldComparator.DisableSkipping();
        }

        return fieldComparator;
    }

    private sealed class AnonymousIntLeafComparator : IntLeafComparator
    {
        public override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly object context;
        private readonly SortedNumericSortField pclass;
        public AnonymousIntLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, IntComparator aclass) : base(context, aclass, true)
        {
            this.context = context;
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousIntComparator : IntComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousIntComparator(int numHits, string field, int? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousIntLeafComparator(context, pclass, this);
        }
    }

    private sealed class AnonymousFloatLeafComparator : FloatLeafComparator
    {
        public override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly LeafReaderContext context;
        private readonly SortedNumericSortField pclass;
        public AnonymousFloatLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, FloatComparator aclass) : base(context, aclass, true)
        {
            this.context = context;
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousFloatComparator : FloatComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousFloatComparator(int numHits, string field, float? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousFloatLeafComparator(context, this.pclass, this);
        }
    }

    private sealed class AnonymousLongLeafComparator : LongLeafComparator
    {
        public override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly LeafReaderContext context;
        private readonly SortedNumericSortField pclass;
        public AnonymousLongLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, LongComparator aclass) : base(context, aclass, true)
        {
            this.context = context;
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousLongComparator : LongComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousLongComparator(int numHits, string field, long? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousLongLeafComparator(context, pclass, this);
        }
    }

    private sealed class AnonymousDoubleLeafComparator : DoubleLeafComparator
    {
        public override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly LeafReaderContext context;
        private readonly SortedNumericSortField pclass;
        public AnonymousDoubleLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, DoubleComparator aclass) : base(context, aclass, true)
        {
            this.context = context;
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousDoubleComparator : DoubleComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousDoubleComparator(int numHits, string field, double? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousDoubleLeafComparator(context, pclass, this);
        }
    }

    private NumericDocValues GetValue(LeafReader reader)
    {
        return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(reader, GetField()), selector, type);
    }

    public override Lucene.Index.IndexSorter GetIndexSorter()
    {
        switch (type)
        {
            case SortField.Type.INT:
                return new IndexSorter.IntSorter(Provider.NAME, (int?)(missingValue), reverse, this.GetValue);
            case SortField.Type.LONG:
                return new IndexSorter.LongSorter(Provider.NAME, (long?)(missingValue), reverse, this.GetValue);
            case SortField.Type.DOUBLE:
                return new IndexSorter.DoubleSorter(Provider.NAME, (double?)(missingValue), reverse, this.GetValue);
            case SortField.Type.FLOAT:
                return new IndexSorter.FloatSorter(Provider.NAME, (float?)(missingValue), reverse, this.GetValue);
            case SortField.Type.CUSTOM:
            case SortField.Type.DOC:
            case SortField.Type.REWRITEABLE:
            case SortField.Type.STRING_VAL:
            case SortField.Type.STRING:
            case SortField.Type.SCORE:
            default:
                throw new InvalidOperationException();
                break;
        }
    }
}