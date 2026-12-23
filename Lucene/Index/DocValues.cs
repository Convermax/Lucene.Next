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

namespace Lucene.Index;
public sealed class DocValues
{
    /* no instantiation */
    private DocValues()
    {
    }

    /// <summary>
    /// An empty {@link BinaryDocValues} which returns no documents
    /// </summary>
    public static BinaryDocValues EmptyBinary()
    {
        return new AnonymousBinaryDocValues();
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        private int doc = -1;
        public override int Advance(int target)
        {
            return doc = NO_MORE_DOCS;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return false;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return doc = NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }

        public override BytesRef BinaryValue()
        {
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
            return null;
        }
    }

    /// <summary>
    /// An empty NumericDocValues which returns no documents
    /// </summary>
    public static NumericDocValues EmptyNumeric()
    {
        return new AnonymousNumericDocValues();
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        private int doc = -1;
        public override int Advance(int target)
        {
            return doc = NO_MORE_DOCS;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return false;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return doc = NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }

        public override long LongValue()
        {
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
            return 0;
        }
    }

    /// <summary>
    /// An empty SortedDocValues which returns {@link BytesRef#EMPTY_BYTES} for every document
    /// </summary>
    public static SortedDocValues EmptySorted()
    {
        BytesRef empty = new BytesRef();
        return new AnonymousSortedDocValues(empty);
    }

    private sealed class AnonymousSortedDocValues : SortedDocValues
    {
        private int doc = -1;
        public override int Advance(int target)
        {
            return doc = NO_MORE_DOCS;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return false;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return doc = NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }

        public override int OrdValue()
        {
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
            return -1;
        }

        public override BytesRef LookupOrd(int ord)
        {
            return empty;
        }

        public override int GetValueCount()
        {
            return 0;
        }

        private readonly BytesRef empty;
        public AnonymousSortedDocValues(BytesRef empty)
        {
            this.empty = empty;
        }
    }

    /// <summary>
    /// An empty SortedNumericDocValues which returns zero values for every document
    /// </summary>
    public static SortedNumericDocValues EmptySortedNumeric()
    {
        return Singleton(EmptyNumeric());
    }

    /// <summary>
    /// An empty SortedDocValues which returns {@link BytesRef#EMPTY_BYTES} for every document
    /// </summary>
    public static SortedSetDocValues EmptySortedSet()
    {
        return Singleton(EmptySorted());
    }

    /// <summary>
    /// Returns a multi-valued view over the provided SortedDocValues
    /// </summary>
    public static SortedSetDocValues Singleton(SortedDocValues dv)
    {
        return new SingletonSortedSetDocValues(dv);
    }

    /// <summary>
    /// Returns a single-valued view of the SortedSetDocValues, if it was previously wrapped with
    /// {@link #singleton(SortedDocValues)}, or null.
    /// </summary>
    public static SortedDocValues UnwrapSingleton(SortedSetDocValues dv)
    {
        if (dv is SingletonSortedSetDocValues ssdv)
        {
            return ssdv.GetSortedDocValues();
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns a single-valued view of the SortedNumericDocValues, if it was previously wrapped with
    /// {@link #singleton(NumericDocValues)}, or null.
    /// </summary>
    public static NumericDocValues UnwrapSingleton(SortedNumericDocValues dv)
    {
        if (dv is SingletonSortedNumericDocValues ssndv)
        {
            return ssndv.GetNumericDocValues();
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns a multi-valued view over the provided NumericDocValues
    /// </summary>
    public static SortedNumericDocValues Singleton(NumericDocValues dv)
    {
        return new SingletonSortedNumericDocValues(dv);
    }

    /// <summary>
    /// Returns whether the provided SortedNumericDocValues is a single-valued view of a
    /// NumericDocValues.
    /// </summary>
    internal static bool IsSingleton(SortedNumericDocValues dv)
    {
        return dv is SingletonSortedNumericDocValues;
    }

    // some helpers, for transition from fieldcache apis.
    // as opposed to the LeafReader apis (which must be strict for consistency), these are lenient
    // helper method: to give a nice error when LeafReader.getXXXDocValues returns null.
    private static void CheckField(LeafReader @in, string field, params DocValuesType[] expected)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null)
        {
            DocValuesType actual = fi.GetDocValuesType();
            throw new InvalidOperationException("unexpected docvalues type " + actual + " for field '" + field + "' " + (expected.Length == 1 ? "(expected=" + expected[0] : "(expected one of " + DummyArrays.ToString(expected)) + "). " + "Re-index with correct docvalues type.");
        }
    }

    /// <summary>
    /// Returns NumericDocValues for the field, or {@link #emptyNumeric()} if it has none.
    /// </summary>
    /// <returns>docvalues instance, or an empty instance if {@code field} does not exist in this
    ///     reader.</returns>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with docvalues.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has docvalues, but the type is not {@link
    ///     DocValuesType#NUMERIC}.</exception>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    public static NumericDocValues GetNumeric(LeafReader reader, string field)
    {
        NumericDocValues dv = reader.GetNumericDocValues(field);
        if (dv == null)
        {
            CheckField(reader, field, DocValuesType.NUMERIC);
            return EmptyNumeric();
        }
        else
        {
            return dv;
        }
    }

    /// <summary>
    /// Returns BinaryDocValues for the field, or {@link #emptyBinary} if it has none.
    /// </summary>
    /// <returns>docvalues instance, or an empty instance if {@code field} does not exist in this
    ///     reader.</returns>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with docvalues.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has docvalues, but the type is not {@link
    ///     DocValuesType#BINARY}.</exception>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    public static BinaryDocValues GetBinary(LeafReader reader, string field)
    {
        BinaryDocValues dv = reader.GetBinaryDocValues(field);
        if (dv == null)
        {
            CheckField(reader, field, DocValuesType.BINARY);
            return EmptyBinary();
        }

        return dv;
    }

    /// <summary>
    /// Returns SortedDocValues for the field, or {@link #emptySorted} if it has none.
    /// </summary>
    /// <returns>docvalues instance, or an empty instance if {@code field} does not exist in this
    ///     reader.</returns>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with docvalues.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has docvalues, but the type is not {@link
    ///     DocValuesType#SORTED}.</exception>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    public static SortedDocValues GetSorted(LeafReader reader, string field)
    {
        SortedDocValues dv = reader.GetSortedDocValues(field);
        if (dv == null)
        {
            CheckField(reader, field, DocValuesType.SORTED);
            return EmptySorted();
        }
        else
        {
            return dv;
        }
    }

    /// <summary>
    /// Returns SortedNumericDocValues for the field, or {@link #emptySortedNumeric} if it has none.
    /// </summary>
    /// <returns>docvalues instance, or an empty instance if {@code field} does not exist in this
    ///     reader.</returns>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with docvalues.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has docvalues, but the type is not {@link
    ///     DocValuesType#SORTED_NUMERIC} or {@link DocValuesType#NUMERIC}.</exception>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    public static SortedNumericDocValues GetSortedNumeric(LeafReader reader, string field)
    {
        SortedNumericDocValues dv = reader.GetSortedNumericDocValues(field);
        if (dv == null)
        {
            NumericDocValues single = reader.GetNumericDocValues(field);
            if (single == null)
            {
                CheckField(reader, field, DocValuesType.SORTED_NUMERIC, DocValuesType.NUMERIC);
                return EmptySortedNumeric();
            }

            return Singleton(single);
        }

        return dv;
    }

    /// <summary>
    /// Returns SortedSetDocValues for the field, or {@link #emptySortedSet} if it has none.
    /// </summary>
    /// <returns>docvalues instance, or an empty instance if {@code field} does not exist in this
    ///     reader.</returns>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with docvalues.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has docvalues, but the type is not {@link
    ///     DocValuesType#SORTED_SET} or {@link DocValuesType#SORTED}.</exception>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    public static SortedSetDocValues GetSortedSet(LeafReader reader, string field)
    {
        SortedSetDocValues dv = reader.GetSortedSetDocValues(field);
        if (dv == null)
        {
            SortedDocValues sorted = reader.GetSortedDocValues(field);
            if (sorted == null)
            {
                CheckField(reader, field, DocValuesType.SORTED, DocValuesType.SORTED_SET);
                return EmptySortedSet();
            }

            dv = Singleton(sorted);
        }

        return dv;
    }

    /// <summary>
    /// Returns {@code true} if the specified docvalues fields have not been updated
    /// </summary>
    public static bool IsCacheable(LeafReaderContext ctx, params string[] fields)
    {
        foreach (string field in fields)
        {
            FieldInfo fi = ctx.Reader().GetFieldInfos().FieldInfo(field);
            if (fi != null && fi.GetDocValuesGen() > -1)
                return false;
        }

        return true;
    }
}