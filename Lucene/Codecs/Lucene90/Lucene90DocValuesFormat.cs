using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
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

namespace Lucene.Codecs.Lucene90;
public sealed class Lucene90DocValuesFormat : DocValuesFormat
{
    private readonly int skipIndexIntervalSize;
    /// <summary>
    /// Default constructor.
    /// </summary>
    public Lucene90DocValuesFormat() : this(DEFAULT_SKIP_INDEX_INTERVAL_SIZE)
    {
    }

    /// <summary>
    /// Doc values fields format with specified skipIndexIntervalSize.
    /// </summary>
    public Lucene90DocValuesFormat(int skipIndexIntervalSize) : base("Lucene90")
    {
        if (skipIndexIntervalSize < 2)
        {
            throw new ArgumentException("skipIndexIntervalSize must be > 1, got [" + skipIndexIntervalSize + "]");
        }

        this.skipIndexIntervalSize = skipIndexIntervalSize;
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new Lucene90DocValuesConsumer(state, skipIndexIntervalSize, DATA_CODEC, DATA_EXTENSION, META_CODEC, META_EXTENSION, SKIP_INDEX_CODEC, SKIP_INDEX_EXTENSION, DISI_CODEC, DISI_EXTENSION);
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        return new Lucene90DocValuesProducer(state, DATA_CODEC, DATA_EXTENSION, META_CODEC, META_EXTENSION, SKIP_INDEX_CODEC, SKIP_INDEX_EXTENSION, DISI_CODEC, DISI_EXTENSION);
    }

    internal static readonly string DATA_CODEC = "Lucene90DocValuesData";
    internal static readonly string DATA_EXTENSION = "dvd";
    internal static readonly string META_CODEC = "Lucene90DocValuesMetadata";
    internal static readonly string META_EXTENSION = "dvm";
    internal static readonly string SKIP_INDEX_CODEC = "Lucene90DocValuesSkipIndex";
    internal static readonly string SKIP_INDEX_EXTENSION = "dvs";
    internal static readonly string DISI_CODEC = "Lucene90DocValuesDISI";
    internal static readonly string DISI_EXTENSION = "dvp";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_SKIPPER_SEPARATE_FILE = 1;
    internal static readonly int VERSION_SKIPPER_MAX_VALUE_COUNT = 2;
    // Moves the sparse-field IndexedDISI from .dvd into a dedicated .dvp file.
    internal static readonly int VERSION_DISI_SEPARATE_FILE = 3;
    // Dense single-valued fields whose skip index intervals each hold a single value don't write
    // values, they are read from the skip index instead.
    internal static readonly int VERSION_VALUES_FROM_SKIPPER = 4;
    internal static readonly int VERSION_CURRENT = VERSION_VALUES_FROM_SKIPPER;
    // indicates docvalues type
    internal static readonly byte NUMERIC = 0;
    internal static readonly byte BINARY = 1;
    internal static readonly byte SORTED = 2;
    internal static readonly byte SORTED_SET = 3;
    internal static readonly byte SORTED_NUMERIC = 4;
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;
    internal static readonly int NUMERIC_BLOCK_SHIFT = 14;
    internal static readonly int NUMERIC_BLOCK_SIZE = 1 << NUMERIC_BLOCK_SHIFT;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_SHIFT = 6;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_SIZE = 1 << TERMS_DICT_BLOCK_LZ4_SHIFT;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_MASK = TERMS_DICT_BLOCK_LZ4_SIZE - 1;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_SHIFT = 10;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_SIZE = 1 << TERMS_DICT_REVERSE_INDEX_SHIFT;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_MASK = TERMS_DICT_REVERSE_INDEX_SIZE - 1;
    // number of documents in an interval
    private static readonly int DEFAULT_SKIP_INDEX_INTERVAL_SIZE = 4096;
    // bytes on an interval:
    //   * 1 byte : number of levels
    //   * 16 bytes: min / max value,
    //   * 8 bytes:  min / max docID
    //   * 4 bytes: number of documents
    private static readonly long SKIP_INDEX_INTERVAL_BYTES = 29L;
    // number of intervals represented as a shift to create a new level, this is 1 << 3 == 8
    // intervals.
    internal static readonly int SKIP_INDEX_LEVEL_SHIFT = 3;
    // max number of levels
    // Increasing this number, it increases how much heap we need at index time.
    // we currently need (1 * 8 * 8 * 8)  = 512 accumulators on heap
    internal static readonly int SKIP_INDEX_MAX_LEVEL = 4;
    // number of bytes to skip when skipping a level. It does not take into account the
    // current interval that is being read.
    internal static readonly long[] SKIP_INDEX_JUMP_LENGTH_PER_LEVEL = new long[SKIP_INDEX_MAX_LEVEL];
    static Lucene90DocValuesFormat()
    {
        // Size of the interval minus read bytes (1 byte for level and 4 bytes for maxDocID)
        SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[0] = SKIP_INDEX_INTERVAL_BYTES - 5L;
        for (int level = 1; level < SKIP_INDEX_MAX_LEVEL; level++)
        {
            // jump from previous level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] = SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level - 1];
            // nodes added by new level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] += (1L << (level * SKIP_INDEX_LEVEL_SHIFT)) * SKIP_INDEX_INTERVAL_BYTES;
            // remove the byte levels added in the previous level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] -= (1L << ((level - 1) * SKIP_INDEX_LEVEL_SHIFT));
        }
    }
}