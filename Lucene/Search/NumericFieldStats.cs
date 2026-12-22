using Lucene.Index;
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
public sealed class NumericFieldStats
{
    private NumericFieldStats()
    {
    }

    /// <summary>
    /// Holds the global statistics for a numeric field.
    /// </summary>
    /// <param name = "min">the global minimum value</param>
    /// <param name = "max">the global maximum value</param>
    /// <param name = "docCount">the total number of documents containing the field</param>
    public record Stats(long min, long max, int docCount)
    {
    }

    /// <summary>
    /// Returns the global statistics for the given numeric field across all segments. Probes {@link
    /// PointValues} first; if unavailable, falls back to {@link DocValuesSkipper}.
    /// </summary>
    /// <param name = "reader">the {@link IndexReader} to query</param>
    /// <param name = "field">the name of the numeric field</param>
    /// <returns>a {@link Stats} containing the global min, max, and doc count, or {@code null} if
    ///     neither {@link PointValues} nor {@link DocValuesSkipper} are available for the field</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public static Stats GetStats(IndexReader reader, string field)
    {
        Stats result = GetStatsFromPoints(reader, field);
        if (result != null)
        {
            return result;
        }

        return GetStatsFromSkipper(reader, field);
    }

    private static Stats GetStatsFromPoints(IndexReader reader, string field)
    {
        byte[] minPacked = PointValues.GetMinPackedValue(reader, field);
        byte[] maxPacked = PointValues.GetMaxPackedValue(reader, field);
        if (minPacked == null || maxPacked == null || minPacked.Length > sizeof(long)  || maxPacked.Length > sizeof(long) )
        {
            return null;
        }

        int docCount = PointValues.GetDocCount(reader, field);
        return new Stats(DecodeLong(minPacked), DecodeLong(maxPacked), docCount);
    }

    private static Stats GetStatsFromSkipper(IndexReader reader, string field)
    {
        long? min = null;
        long? max = null;
        int docCount = 0;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            LeafReader leafReader = ctx.Reader();
            if (leafReader.GetFieldInfos().FieldInfo(field) == null)
            {
                continue;
            }

            DocValuesSkipper skipper = leafReader.GetDocValuesSkipper(field);
            if (skipper == null)
            {
                return null;
            }

            if (min == null && max == null)
            {
                min = skipper.MinValue();
                max = skipper.MaxValue();
            }
            else
            {
                min = Math.Min(min.Value, skipper.MinValue());
                max = Math.Max(max.Value, skipper.MaxValue());
            }

            docCount += skipper.DocCount();
        }

        if (min == null || max == null)
        {
            return null;
        }

        return new Stats(min.Value, max.Value, docCount);
    }

    /// <summary>
    /// Decodes a packed {@code byte[]} point value into a {@code long}. Handles any packed value
    /// length from 1 to 8 bytes, covering {@code HalfFloatPoint} (2 bytes), {@code IntField} (4
    /// bytes), {@code LongField} (8 bytes), and any other width that uses the standard sortable
    /// encoding (big-endian with sign bit flipped).
    /// </summary>
    private static long DecodeLong(byte[] packed)
    {
        if (!(packed.Length >= 1 && packed.Length <= sizeof(long) ))
            throw new InvalidOperationException("packed.length>=1&&packed.length<=sizeof(long) ");
        long result = (byte)((packed[0] ^ 0x80));
        for (int i = 1; i < packed.Length; i++)
        {
            result = (result << 8) | (packed[i] & 0xFF);
        }

        return result;
    }
}