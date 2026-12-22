using Lucene.Document;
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

namespace Lucene.Search;
public class SortField: IEquatable<object>
{
    /// <summary>
    /// Specifies the type of the terms to be sorted, or special types such as CUSTOM
    /// </summary>
    public enum Type
    {
        /// <summary>
        /// Sort by document score (relevance). Sort values are Float and higher values are at the front.
        /// </summary>
        SCORE,
        /// <summary>
        /// Sort by document number (index order). Sort values are Integer and lower values are at the
        /// front.
        /// </summary>
        DOC,
        /// <summary>
        /// Sort using term values as Strings. Sort values are String and lower values are at the front.
        /// </summary>
        STRING,
        /// <summary>
        /// Sort using term values as encoded Integers. Sort values are Integer and lower values are at
        /// the front. Fields must either be not indexed, or indexed with {@link IntPoint}.
        /// </summary>
        INT,
        /// <summary>
        /// Sort using term values as encoded Floats. Sort values are Float and lower values are at the
        /// front. Fields must either be not indexed, or indexed with {@link FloatPoint}.
        /// </summary>
        FLOAT,
        /// <summary>
        /// Sort using term values as encoded Longs. Sort values are Long and lower values are at the
        /// front. Fields must either be not indexed, or indexed with {@link LongPoint}.
        /// </summary>
        LONG,
        /// <summary>
        /// Sort using term values as encoded Doubles. Sort values are Double and lower values are at the
        /// front. Fields must either be not indexed, or indexed with {@link DoublePoint}.
        /// </summary>
        DOUBLE,
        /// <summary>
        /// Sort using a custom Comparator. Sort values are any Comparable and sorting is done according
        /// to natural order.
        /// </summary>
        CUSTOM,
        /// <summary>
        /// Sort using term values as Strings, but comparing by value (using String.compareTo) for all
        /// comparisons. This is typically slower than {@link #STRING}, which uses ordinals to do the
        /// sorting.
        /// </summary>
        STRING_VAL,
        /// <summary>
        /// Force rewriting of SortField using {@link SortField#rewrite(IndexSearcher)} before it can be
        /// used for sorting
        /// </summary>
        REWRITEABLE
    }

    /// <summary>
    /// Represents sorting by document score (relevance).
    /// </summary>
    public static readonly SortField FIELD_SCORE = new SortField(null, Type.SCORE);
    /// <summary>
    /// Represents sorting by document number (index order).
    /// </summary>
    public static readonly SortField FIELD_DOC = new SortField(null, Type.DOC);
    private readonly string field;
    // defaults to determining type dynamically
    private readonly Type type;
    // defaults to natural order
    public readonly bool reverse;
    // Used for CUSTOM sort
    private FieldComparatorSource comparatorSource;
    // Used for 'sortMissingFirst/Last'
    protected readonly object missingValue;
    // Indicates if sort should be optimized with indexed data. Set to true by default.
    private bool optimizeSortWithIndexedData = true;
    /// <summary>
    /// Creates a sort by terms in the given field with the type of term values explicitly given.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Can be <code>null</code> if <code>type</code> is SCORE
    ///     or DOC.</param>
    /// <param name = "type">Type of values in the terms.</param>
    public SortField(string field, Type type) : this(field, type, false, null)
    {
    }

    /// <summary>
    /// Creates a sort by terms in the given field with the type of term values explicitly given.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Can be <code>null</code> if <code>type</code> is SCORE
    ///     or DOC.</param>
    /// <param name = "type">Type of values in the terms.</param>
    public SortField(string field, Type type, bool reverse) : this(field, type, reverse, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by terms in the given field with the type of term values
    /// explicitly given.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Can be <code>null</code> if <code>type</code> is SCORE
    ///     or DOC.</param>
    /// <param name = "type">Type of values in the terms.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortField(string field, Type type, bool reverse, object missingValue)
    {
        this.field = field;
        this.type = type;
        this.reverse = reverse;
        this.missingValue = missingValue;
        ValidateField(field, type, missingValue);
    }

    /// <summary>
    /// Creates a sort with a custom comparison function.
    /// </summary>
    /// <param name = "field">Name of field to sort by; cannot be <code>null</code>.</param>
    /// <param name = "comparator">Returns a comparator for sorting hits.</param>
    public SortField(string field, FieldComparatorSource comparator) : this(field, comparator, false)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, with a custom comparison function.
    /// </summary>
    /// <param name = "field">Name of field to sort by; cannot be <code>null</code>.</param>
    /// <param name = "comparator">Returns a comparator for sorting hits.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortField(string field, FieldComparatorSource comparator, bool reverse)
    {
        this.field = field;
        this.type = Type.CUSTOM;
        this.reverse = reverse;
        this.comparatorSource = comparator;
        // missingValue factored into comparator source
        this.missingValue = null;
        ValidateField(field, type, null);
    }

    /// <summary>
    /// A SortFieldProvider for field sorts
    /// </summary>
    public sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this Provider is registered under
        /// </summary>
        public static readonly string NAME = "SortField";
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
            if (@in.ReadInt() == 1)
            {
                // missing object
                switch (type)
                {
                    case SortField.Type.STRING:
                        int missingString = @in.ReadInt();
                        if (missingString == 1)
                        {
                            return new SortField(field, type, reverse, STRING_FIRST);
                        }
                        else
                        {
                            return new SortField(field, type, reverse, STRING_LAST);
                        }

                    case INT:
                        return new SortField(field, type, reverse, @in.ReadInt());
                    case LONG:
                        return new SortField(field, type, reverse, @in.ReadLong());
                    case FLOAT:
                        return new SortField(field, type, reverse, NumericUtils.SortableIntToFloat(@in.ReadInt()));
                    case DOUBLE:
                        return new SortField(field, type, reverse, NumericUtils.SortableLongToDouble(@in.ReadLong()));
                    case CUSTOM:
                    case DOC:
                    case REWRITEABLE:
                    case STRING_VAL:
                    case SCORE:
                    default:
                        throw new ArgumentException("Cannot deserialize sort of type " + type);
                        break;
                }
            }

            return new SortField(field, type, reverse, null);
        }

        public override void WriteSortField(SortField sf, Lucene.Store.DataOutput @out)
        {
            sf.Serialize(@out);
        }
    }

    protected static Type ReadType(Lucene.Store.DataInput @in)
    {
        string type = @in.ReadString();
        try
        {
            return Enum.Parse<Type>(type);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException("Can't deserialize SortField - unknown type " + type, e);
        }
    }

    private void Serialize(Lucene.Store.DataOutput @out)
    {
        @out.WriteString(field);
        @out.WriteString(type.ToString());
        @out.WriteInt(reverse ? 1 : 0);
        if (missingValue == null)
        {
            @out.WriteInt(0);
        }
        else
        {
            @out.WriteInt(1);
            switch (type)
            {
                case SortField.Type.STRING:
                    if (missingValue == STRING_LAST)
                    {
                        @out.WriteInt(0);
                    }
                    else if (missingValue == STRING_FIRST)
                    {
                        @out.WriteInt(1);
                    }
                    else
                    {
                        throw new ArgumentException("Cannot serialize missing value of " + missingValue + " for type STRING");
                    }

                    break;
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
                default:
                    throw new ArgumentException("Cannot serialize SortField of type " + type);
                    break;
            }
        }
    }

    /// <summary>
    /// Pass this as a missingValue constructor parameter to have missing string values sort first.
    /// </summary>
    public static readonly object STRING_FIRST = new Anonymousobject();
    private sealed class Anonymousobject : object
    {
        public override string ToString()
        {
            return "SortField.STRING_FIRST";
        }
    }

    /// <summary>
    /// Pass this as a missingValue constructor parameter to have missing string values sort last.
    /// </summary>
    public static readonly object STRING_LAST = new Anonymousobject1();
    private sealed class Anonymousobject1 : object
    {
        public override string ToString()
        {
            return "SortField.STRING_LAST";
        }
    }

    /// <summary>
    /// Return the value to use for documents that don't have a value. A value of {@code null}
    /// indicates that default should be used.
    /// </summary>
    public virtual object GetMissingValue()
    {
        return missingValue;
    }

    // Sets field & type, and ensures field is not NULL unless
    // type is SCORE or DOC
    private void ValidateField(string field, Type type, object missingValue)
    {
        if (field == null)
        {
            if (type != Type.SCORE && type != Type.DOC)
            {
                throw new ArgumentException("field can only be null when type is SCORE or DOC");
            }
        }

        if (type == Type.STRING)
        {
            if (missingValue != null && missingValue != STRING_FIRST && missingValue != STRING_LAST)
            {
                throw new ArgumentException("For Type.STRING, missing value must be either STRING_FIRST or STRING_LAST");
            }
        }
    }

    /// <summary>
    /// Returns the name of the field. Could return <code>null</code> if the sort is by SCORE or DOC.
    /// </summary>
    /// <returns>Name of field, possibly <code>null</code>.</returns>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// Returns the type of contents in the field.
    /// </summary>
    /// <returns>One of the constants SCORE, DOC, STRING, INT or FLOAT.</returns>
    public new virtual Type GetType()
    {
        return type;
    }

    /// <summary>
    /// Returns whether the sort should be reversed.
    /// </summary>
    /// <returns>True if natural order should be reversed.</returns>
    public virtual bool GetReverse()
    {
        return reverse;
    }

    /// <summary>
    /// Returns the {@link FieldComparatorSource} used for custom sorting
    /// </summary>
    public virtual FieldComparatorSource GetComparatorSource()
    {
        return comparatorSource;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        switch (type)
        {
            case SortField.Type.SCORE:
                buffer.Append("<score>");
                break;
            case SortField.Type.DOC:
                buffer.Append("<doc>");
                break;
            case SortField.Type.STRING:
                buffer.Append("<string" + ": \"").Append(field).Append("\">");
                break;
            case SortField.Type.STRING_VAL:
                buffer.Append("<string_val" + ": \"").Append(field).Append("\">");
                break;
            case SortField.Type.INT:
                buffer.Append("<int" + ": \"").Append(field).Append("\">");
                break;
            case SortField.Type.LONG:
                buffer.Append("<long: \"").Append(field).Append("\">");
                break;
            case SortField.Type.FLOAT:
                buffer.Append("<float" + ": \"").Append(field).Append("\">");
                break;
            case SortField.Type.DOUBLE:
                buffer.Append("<double" + ": \"").Append(field).Append("\">");
                break;
            case SortField.Type.CUSTOM:
                buffer.Append("<custom:\"").Append(field).Append("\": ").Append(comparatorSource).Append('>');
                break;
            case SortField.Type.REWRITEABLE:
                buffer.Append("<rewriteable: \"").Append(field).Append("\">");
                break;
            default:
                buffer.Append("<???: \"").Append(field).Append("\">");
                break;
        }

        if (reverse)
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Returns true if <code>o</code> is equal to this. If a {@link FieldComparatorSource} was
    /// provided, it must properly implement equals (unless a singleton is always used).
    /// </summary>
    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is SortField other))
        {
            return false;
        }

        return (Objects.Equals(other.field, this.field) && other.type == this.type && other.reverse == this.reverse && Objects.Equals(this.comparatorSource, other.comparatorSource) && Objects.Equals(this.missingValue, other.missingValue));
    }

    /// <summary>
    /// Returns a hash code for this {@link SortField} instance. If a {@link FieldComparatorSource} was
    /// provided, it must properly implement hashCode (unless a singleton is always used).
    /// </summary>
    public override int GetHashCode()
    {
        return Objects.Hash(field.GetHashCode(), type.GetHashCode(), reverse.GetHashCode(), comparatorSource.GetHashCode(), missingValue);
    }

    /// <summary>
    /// Returns the {@link FieldComparator} to use for sorting.
    /// </summary>
    /// <param name = "numHits">number of top hits the queue will store</param>
    /// <param name = "pruning">controls how can the comparator to skip documents via {@link
    ///     LeafFieldComparator#competitiveIterator()}</param>
    /// <returns>{@link FieldComparator} to use when sorting</returns>
    /// <remarks>@lucene.experimental</remarks>
    public virtual FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        FieldComparator fieldComparator;
        switch (type)
        {
            case SortField.Type.SCORE:
                fieldComparator = new FieldComparator.RelevanceComparator(numHits);
                break;
            case SortField.Type.DOC:
                fieldComparator = new DocComparator(numHits, reverse, pruning);
                break;
            case SortField.Type.INT:
                fieldComparator = new IntComparator(numHits, field, (int?)(missingValue), reverse, pruning);
                break;
            case SortField.Type.FLOAT:
                fieldComparator = new Lucene.Search.Comparators.FloatComparator(numHits, field, (float?)(missingValue), reverse, pruning);
                break;
            case SortField.Type.LONG:
                fieldComparator = new LongComparator(numHits, field, (long?)(missingValue), reverse, pruning);
                break;
            case SortField.Type.DOUBLE:
                fieldComparator = new DoubleComparator(numHits, field, (double?)(missingValue), reverse, pruning);
                break;
            case SortField.Type.CUSTOM:
                if (!(comparatorSource != null))
                    throw new InvalidOperationException("comparatorSource!=null");
                fieldComparator = comparatorSource.NewComparator(field, numHits, pruning, reverse);
                break;
            case SortField.Type.STRING:
                fieldComparator = new TermOrdValComparator(numHits, field, missingValue == STRING_LAST, reverse, pruning);
                break;
            case SortField.Type.STRING_VAL:
                fieldComparator = new FieldComparator.TermValComparator(numHits, field, missingValue == STRING_LAST);
                break;
            case SortField.Type.REWRITEABLE:
                throw new InvalidOperationException("SortField needs to be rewritten through Sort.rewrite(..) and SortField.rewrite(..)");
            default:
                throw new InvalidOperationException("Illegal sort type: " + type);
                break;
        }

        if (GetOptimizeSortWithIndexedData() == false)
        {
            fieldComparator.DisableSkipping();
        }

        return fieldComparator;
    }

    /// <summary>
    /// Rewrites this SortField, returning a new SortField if a change is made. Subclasses should
    /// override this define their rewriting behavior when this SortField is of type {@link
    /// SortField.Type#REWRITEABLE}
    /// </summary>
    /// <param name = "searcher">IndexSearcher to use during rewriting</param>
    /// <returns>New rewritten SortField, or {@code this} if nothing has changed.</returns>
    /// <exception cref = "IOException">Can be thrown by the rewriting</exception>
    /// <remarks>@lucene.experimental</remarks>
    public virtual SortField Rewrite(IndexSearcher searcher)
    {
        return this;
    }

    /// <summary>
    /// Whether the relevance score is needed to sort documents.
    /// </summary>
    public virtual bool NeedsScores()
    {
        return type == Type.SCORE;
    }

    /// <summary>
    /// Returns an {@link IndexSorter} used for sorting index segments by this SortField.
    /// 
    /// <p>If the SortField cannot be used for index sorting (for example, if it uses scores or other
    /// query-dependent values) then this method should return {@code null}
    /// 
    /// <p>SortFields that implement this method should also implement a companion {@link
    /// SortFieldProvider} to serialize and deserialize the sort in index segment headers
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual Lucene.Index.IndexSorter GetIndexSorter()
    {
        switch (type)
        {
            case SortField.Type.STRING:
                return new IndexSorter.StringSorter(Provider.NAME, missingValue, reverse, ((reader) => DocValues.GetSorted(reader, field)));
            case SortField.Type.INT:
                return new IndexSorter.IntSorter(Provider.NAME, (int?)(missingValue), reverse, ((reader) => DocValues.GetNumeric(reader, field)));
            case SortField.Type.LONG:
                return new IndexSorter.LongSorter(Provider.NAME, (long?)(missingValue), reverse, ((reader) => DocValues.GetNumeric(reader, field)));
            case SortField.Type.DOUBLE:
                return new IndexSorter.DoubleSorter(Provider.NAME, (double?)(missingValue), reverse, ((reader) => DocValues.GetNumeric(reader, field)));
            case SortField.Type.FLOAT:
                return new IndexSorter.FloatSorter(Provider.NAME, (float?)(missingValue), reverse, ((reader) => DocValues.GetNumeric(reader, field)));
            case SortField.Type.CUSTOM:
            case SortField.Type.DOC:
            case SortField.Type.REWRITEABLE:
            case SortField.Type.STRING_VAL:
            case SortField.Type.SCORE:
            default:
                return null;
                break;
        }
    }

    /// <summary>
    /// Enables/disables numeric sort optimization to use the indexed data.
    /// 
    /// <p>Enabled by default. By default, sorting on a numeric field activates point sort optimization
    /// that can efficiently skip over non-competitive hits. Sort optimization has a number of
    /// requirements, one of which is that SortField.Type matches the Point type with which the field
    /// was indexed (e.g. sort on IntPoint field should use SortField.Type.INT). Another requirement is
    /// that the same data is indexed with points and doc values for the field.
    /// 
    /// <p>By default, sorting on a SORTED(_SET) field activates sort optimization that can efficiently
    /// skip over non-competitive hits. Sort optimization requires that the same data is indexed with
    /// term index and doc values for the field.
    /// </summary>
    /// <param name = "optimizeSortWithIndexedData">providing {@code false} disables the optimization, in cases
    ///     where these requirements can't be met.</param>
    /// <remarks>
    /// @deprecatedshould only be used for compatibility with 8.x indices that got created with
    ///     inconsistent data across fields, or the wrong sort configuration in the index sort
    /// </remarks>
    [Obsolete("Obsolete")]
    public virtual void SetOptimizeSortWithIndexedData(bool optimizeSortWithIndexedData)
    {
        this.optimizeSortWithIndexedData = optimizeSortWithIndexedData;
    }

    /// <summary>
    /// Returns whether sort optimization should be optimized with indexed data
    /// </summary>
    /// <returns>whether sort optimization should be optimized with indexed data</returns>
    [Obsolete("Obsolete")]
    public virtual bool GetOptimizeSortWithIndexedData()
    {
        return optimizeSortWithIndexedData;
    }

    /// <summary>
    /// Enables/disables numeric sort optimization to use the Points index.
    /// 
    /// <p>Enabled by default. By default, sorting on a numeric field activates point sort optimization
    /// that can efficiently skip over non-competitive hits. Sort optimization has a number of
    /// requirements, one of which is that SortField.Type matches the Point type with which the field
    /// was indexed (e.g. sort on IntPoint field should use SortField.Type.INT). Another requirement is
    /// that the same data is indexed with points and doc values for the field.
    /// </summary>
    /// <param name = "optimizeSortWithPoints">providing {@code false} disables the optimization, in cases where
    ///     these requirements can't be met.</param>
    /// <remarks>
    /// @deprecatedshould only be used for compatibility with 8.x indices that got created with
    ///     inconsistent data across fields, or the wrong sort configuration in the index sort. This is
    ///     a duplicate method for {@code SortField#setOptimizeSortWithIndexedData}.
    /// </remarks>
    [Obsolete("Obsolete")]
    public virtual void SetOptimizeSortWithPoints(bool optimizeSortWithPoints)
    {
        SetOptimizeSortWithIndexedData(optimizeSortWithPoints);
    }

    /// <summary>
    /// Returns whether sort optimization should be optimized with points index
    /// </summary>
    /// <returns>whether sort optimization should be optimized with points index</returns>
    /// <remarks>@deprecatedThis is a duplicate method for {@code SortField#getOptimizeSortWithIndexedData}.</remarks>
    [Obsolete("Obsolete")]
    public virtual bool GetOptimizeSortWithPoints()
    {
        return GetOptimizeSortWithIndexedData();
    }
}