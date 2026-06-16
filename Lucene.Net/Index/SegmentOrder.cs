using Lucene.Search;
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
public abstract class SegmentOrder
{
    /// <summary>
    /// Produces a new view over an IndexReader by re-ordering the reader's segments
    /// </summary>
    public abstract IndexReader Reorder(IndexReader reader);
    /// <summary>
    /// Builds a SegmentSorter that will reorder segments based on a given numeric Sort, such that
    /// higher-sorting hits are more likely to be visited first, allowing early termination to more
    /// efficiently skip whole segments. If the primary SortField of the Sort is not numeric then the
    /// returned SegmentSorter will have no effect.
    /// </summary>
    public static SegmentOrder FromSort(Sort sort)
    {
        SortField primarySort = sort.GetSort()[0];
        object missingValue = primarySort.GetMissingValue();
        SortField.Type type = primarySort.GetType();
        if (primarySort is SortedNumericSortField snsf)
        {
            type = snsf.GetNumericType();
        }

        return type switch
        {
            INT => NumericSorter(primarySort.GetField(), missingValue == null ? null : ((int)(missingValue)).LongValue(), primarySort.GetReverse(), ((b) => NumericUtils.SortableBytesToInt(b, 0))),
            LONG => NumericSorter(primarySort.GetField(), missingValue == null ? null : (long)(missingValue), primarySort.GetReverse(), ((b) => NumericUtils.SortableBytesToLong(b, 0))),
            FLOAT => NumericSorter(primarySort.GetField(), missingValue == null ? null : (long)(NumericUtils.FloatToSortableInt((float)(missingValue))), primarySort.GetReverse(), ((b) => NumericUtils.SortableBytesToInt(b, 0))),
            DOUBLE => NumericSorter(primarySort.GetField(), missingValue == null ? null : NumericUtils.DoubleToSortableLong((double)(missingValue)), primarySort.GetReverse(), ((b) => NumericUtils.SortableBytesToLong(b, 0))),
            _ => new AnonymousSegmentOrder()};
    }

    private sealed class AnonymousSegmentOrder : SegmentOrder
    {
        public override IndexReader Reorder(IndexReader reader)
        {
            return reader;
        }
    }

    private static SegmentOrder NumericSorter(string field, long missingValue, bool reverse, ToLongFunction<byte[]> pointDecoder)
    {
        NumericFieldReaderContextComparator comparator = new NumericFieldReaderContextComparator(field, missingValue, reverse, pointDecoder);
        return new AnonymousSegmentOrder1(this, comparator);
    }

    private sealed class AnonymousBaseCompositeReader : BaseCompositeReader
    {
        protected void DoClose()
        {
        }

        public CacheHelper GetReaderCacheHelper()
        {
            return reader.GetReaderCacheHelper();
        }

        private readonly object arg1;
        private readonly object comparator;
        private readonly IndexReader reader;
        public AnonymousBaseCompositeReader(object arg1, object comparator, IndexReader reader) : base(arg1, comparator)
        {
            this.comparator = comparator;
            this.reader = reader;
        }
    }

    private sealed class AnonymousSegmentOrder1 : SegmentOrder
    {
        public override IndexReader Reorder(IndexReader reader)
        {
            return new AnonymousBaseCompositeReader(reader.Leaves().Stream().Map(LeafReaderContext.Reader()).ToArray<LeafReader[]>(), comparator, reader);
        }

        private readonly SegmentOrder pclass;
        private readonly NumericFieldReaderContextComparator comparator;
        public AnonymousSegmentOrder1(SegmentOrder pclass, NumericFieldReaderContextComparator comparator)
        {
            this.pclass = pclass;
            this.comparator = comparator;
        }
    }

    private class NumericFieldReaderContextComparator : IComparer<LeafReader>
    {
        private readonly Dictionary<object, long> cachedSortValues = new Dictionary();
        private readonly string field;
        private readonly bool reverse;
        private readonly long missingValue;
        private readonly ToLongFunction<byte[]> pointDecoder;
        internal NumericFieldReaderContextComparator(string field, long missingValue, bool reverse, ToLongFunction<byte[]> pointDecoder)
        {
            this.field = field;
            this.missingValue = missingValue;
            this.reverse = reverse;
            this.pointDecoder = pointDecoder;
        }

        public virtual int Compare(LeafReader o1, LeafReader o2)
        {
            return reverse ? Long.Compare(GetSortValue(o2), GetSortValue(o1)) : Long.Compare(GetSortValue(o1), GetSortValue(o2));
        }

        private long GetSortValue(LeafReader reader)
        {
            IndexReader.CacheKey key = reader.GetCoreCacheHelper().GetKey();
            if (cachedSortValues.ContainsKey(key) == false)
            {
                cachedSortValues.Put(key, LoadSortValue(reader));
            }

            return cachedSortValues[key];
        }

        private long LoadSortValue(LeafReader reader)
        {
            try
            {
                DocValuesSkipper skipper = reader.GetDocValuesSkipper(field);
                if (skipper != null)
                {
                    if (skipper.DocCount() == reader.MaxDoc() || missingValue == null)
                    {
                        return reverse ? skipper.MaxValue() : skipper.MinValue();
                    }

                    if (reverse)
                    {
                        return Math.Max(skipper.MaxValue(), missingValue);
                    }
                    else
                    {
                        return Math.Min(skipper.MinValue(), missingValue);
                    }
                }

                PointValues pointValues = reader.GetPointValues(field);
                if (pointValues != null)
                {
                    if (pointValues.GetDocCount() == reader.MaxDoc() || missingValue == null)
                    {
                        if (reverse)
                        {
                            return pointDecoder.ApplyAsLong(pointValues.GetMaxPackedValue());
                        }
                        else
                        {
                            return pointDecoder.ApplyAsLong(pointValues.GetMinPackedValue());
                        }
                    }

                    if (reverse)
                    {
                        return Math.Max(pointDecoder.ApplyAsLong(pointValues.GetMaxPackedValue()), missingValue);
                    }
                    else
                    {
                        return Math.Min(pointDecoder.ApplyAsLong(pointValues.GetMinPackedValue()), missingValue);
                    }
                }
            }
            catch (System.IO.IOException _)
            {
                // We can't rethrow exceptions from inside a Comparator, so we instead
                // return as if there are no index structures to read values from.
                return reverse ? long.MaxValue : long.MinValue;
            }

            return reverse ? long.MaxValue : long.MinValue;
        }
    }
}