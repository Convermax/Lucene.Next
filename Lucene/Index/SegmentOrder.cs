using Lucene.Search;
using Lucene.Util;
using static Lucene.Search.SortField.Type;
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
            INT => NumericSorter(primarySort.GetField(), missingValue == null ? null : ((int)(missingValue)), primarySort.GetReverse(), ((b) => NumericUtils.SortableBytesToInt(b, 0))),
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

    private static SegmentOrder NumericSorter(string field, long? missingValue, bool reverse, ToLongFunction<byte[]> pointDecoder)
    {
        NumericFieldReaderContextComparator comparator = new NumericFieldReaderContextComparator(field, missingValue, reverse, pointDecoder);
        return new AnonymousSegmentOrder1(comparator);
    }

    private sealed class AnonymousBaseCompositeReader : BaseCompositeReader<LeafReader>
    {
        public override void DoClose()
        {
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return reader.GetReaderCacheHelper();
        }

        private readonly IndexReader reader;
        public AnonymousBaseCompositeReader(LeafReader[] arg1, NumericFieldReaderContextComparator comparator, IndexReader reader) : base(arg1, comparator)
        {
            this.reader = reader;
        }
    }

    private sealed class AnonymousSegmentOrder1 : SegmentOrder
    {
        public override IndexReader Reorder(IndexReader reader)
        {
            return new AnonymousBaseCompositeReader(reader.Leaves().Stream().Map(v=>v.Reader()).ToArray(), comparator, reader);
        }

        private readonly NumericFieldReaderContextComparator comparator;
        public AnonymousSegmentOrder1(NumericFieldReaderContextComparator comparator)
        {
            this.comparator = comparator;
        }
    }

    private class NumericFieldReaderContextComparator : IComparer<LeafReader>
    {
        private readonly Dictionary<object, long> cachedSortValues = new Dictionary<object, long>();
        private readonly string field;
        private readonly bool reverse;
        private readonly long? missingValue;
        private readonly ToLongFunction<byte[]> pointDecoder;
        internal NumericFieldReaderContextComparator(string field, long? missingValue, bool reverse, ToLongFunction<byte[]> pointDecoder)
        {
            this.field = field;
            this.missingValue = missingValue;
            this.reverse = reverse;
            this.pointDecoder = pointDecoder;
        }

        public virtual int Compare(LeafReader o1, LeafReader o2)
        {
            return reverse ? GetSortValue(o2).CompareTo(GetSortValue(o1)) : GetSortValue(o1).CompareTo(GetSortValue(o2));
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
                        return Math.Max(skipper.MaxValue(), missingValue.Value);
                    }
                    else
                    {
                        return Math.Min(skipper.MinValue(), missingValue.Value);
                    }
                }

                PointValues pointValues = reader.GetPointValues(field);
                if (pointValues != null)
                {
                    if (pointValues.GetDocCount() == reader.MaxDoc() || missingValue == null)
                    {
                        if (reverse)
                        {
                            return pointDecoder(pointValues.GetMaxPackedValue());
                        }
                        else
                        {
                            return pointDecoder(pointValues.GetMinPackedValue());
                        }
                    }

                    if (reverse)
                    {
                        return Math.Max(pointDecoder(pointValues.GetMaxPackedValue()), missingValue.Value);
                    }
                    else
                    {
                        return Math.Min(pointDecoder(pointValues.GetMinPackedValue()), missingValue.Value);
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