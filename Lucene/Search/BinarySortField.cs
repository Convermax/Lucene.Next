using Lucene.Index;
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

namespace Lucene.Search;
public class BinarySortField : SortField
{
    private readonly string providerName;
    /// <summary>
    /// Creates a sort, possibly in reverse, by the unsigned byte order of the field's value.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public BinarySortField(string field, bool reverse) : this(field, reverse, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by the unsigned byte order of the field's value, with the
    /// given handling of missing values.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "missingValue">{@link SortField#STRING_FIRST}, {@link SortField#STRING_LAST}, or {@code
    ///     null} (missing first).</param>
    public BinarySortField(string field, bool reverse, object missingValue) : this(field, reverse, missingValue, Provider.NAME)
    {
    }

    /// <summary>
    /// Creates a sort for a subclass that overrides {@link #getSortKeyDocValues(LeafReader)}.
    /// 
    /// <p>The subclass must supply the name of a dedicated {@link SortFieldProvider} (registered via
    /// SPI) whose {@link SortFieldProvider#readSortField} reconstructs the subclass, so that the same
    /// sort-key derivation is used when the index sort is read back and on merge.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "missingValue">{@link SortField#STRING_FIRST}, {@link SortField#STRING_LAST}, or {@code
    ///     null}.</param>
    /// <param name = "providerName">the SPI name of the companion {@link SortFieldProvider}.</param>
    protected BinarySortField(string field, bool reverse, object missingValue, string providerName) : base(field, SortField.Type.CUSTOM, reverse, missingValue)
    {
        if (missingValue != null && missingValue != STRING_FIRST && missingValue != STRING_LAST)
        {
            throw new ArgumentException("missing value for BinarySortField must be null, STRING_FIRST or STRING_LAST");
        }

        if (providerName == null)
        {
            throw new NullReferenceException("providerName must not be null");
        }

        this.providerName = providerName;
    }

    /// <summary>
    /// A SortFieldProvider for this sort
    /// </summary>
    public sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string NAME = "BinarySortField";
        /// <summary>
        /// Creates a new Provider
        /// </summary>
        public Provider() : base(NAME)
        {
        }

        public override SortField ReadSortField(Lucene.Store.DataInput @in)
        {
            string field = @in.ReadString();
            bool reverse = @in.ReadInt() == 1;
            int missingValue = @in.ReadInt();
            if (missingValue == 1)
            {
                return new BinarySortField(field, reverse, SortField.STRING_FIRST);
            }
            else if (missingValue == 2)
            {
                return new BinarySortField(field, reverse, SortField.STRING_LAST);
            }

            return new BinarySortField(field, reverse);
        }

        public override void WriteSortField(SortField sf, Lucene.Store.DataOutput @out)
        {
            if (Asserts.Enabled && !(sf is BinarySortField))
                throw new InvalidOperationException("sfisBinarySortField");
            ((BinarySortField)(sf)).Serialize(@out);
        }
    }

    private void Serialize(Lucene.Store.DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteInt(reverse ? 1 : 0);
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
    /// Returns the per-document sort key, as a {@link BinaryDocValues} whose {@link
    /// BinaryDocValues#binaryValue()} is the bytes to sort on. The default returns the field's values
    /// unchanged; override to derive a key from the stored bytes and/or other doc-values fields of the
    /// segment.
    /// 
    /// <p>Values are read in increasing docID order; advance any underlying doc values with {@link
    /// DocIdSetIterator#nextDoc()} only, since at flush time the in-memory doc values do not support
    /// {@code advanceExact}. The returned key has the same lifetime as {@link
    /// BinaryDocValues#binaryValue()} (valid until the next call) and need not be a copy.
    /// </summary>
    protected virtual BinaryDocValues GetSortKeyDocValues(LeafReader reader)
    {
        return DocValues.GetBinary(reader, GetField());
    }

    /// <summary>
    /// Unsigned byte order comparator that treats a {@code null} argument as a missing value.
    /// </summary>
    private IComparer<BytesRef> Comparator()
    {
        bool missingLast = missingValue == SortField.STRING_LAST;
        return WrapperUtils.Create<BytesRef>((a, b) =>
        {
            if (a == null || b == null)
            {
                if (a == b)
                {
                    return 0;
                }

                int c = (a == null) ? -1 : 1;
                return missingLast ? -c : c;
            }

            return a.CompareTo(b);
        });
    }

    public override Lucene.Index.IndexSorter GetIndexSorter()
    {
        return new IndexSorter.BinarySorter(providerName, reverse, Comparator(), (v) => this.GetSortKeyDocValues(v));
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new AnonymousTermValComparator(numHits, GetField(), missingValue == SortField.STRING_LAST, this);
    }

    private sealed class AnonymousTermValComparator : FieldComparator.TermValComparator
    {
        protected override BinaryDocValues GetBinaryDocValues(LeafReaderContext context, string field)
        {
            return this.pclass.GetSortKeyDocValues(context.Reader());
        }

        private readonly object numHits;
        private readonly object arg1;
        private readonly object arg2;
        private readonly BinarySortField pclass;
        public AnonymousTermValComparator(int numHits, string arg1, bool arg2, BinarySortField pclass) : base(numHits, arg1, arg2)
        {
            this.numHits = numHits;
            this.pclass = pclass;
        }
    }

    public override int GetHashCode()
    {
        return 31 * base.GetHashCode() + providerName.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (!base.Equals(obj))
        {
            return false;
        }

        if ((this as Object).GetType() != obj.GetType())
        {
            return false;
        }

        BinarySortField other = (BinarySortField)(obj);
        return providerName.Equals(other.providerName);
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<binary: \"").Append(GetField()).Append("\">");
        if (GetReverse())
        {
            buffer.Append('!');
        }

        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        return buffer.ToString();
    }
}