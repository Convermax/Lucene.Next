using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.TermsEnum;
using static Lucene.Index.DocValuesType;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Compress;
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
using System.IO;
using Lucene.Internal.Vectorization;

namespace Lucene.Codecs.Lucene90;
internal sealed class Lucene90DocValuesProducer : DocValuesProducer
{
    private readonly IntObjectHashMap<NumericEntry> numerics;
    private readonly IntObjectHashMap<BinaryEntry> binaries;
    private readonly IntObjectHashMap<SortedEntry> sorted;
    private readonly IntObjectHashMap<SortedSetEntry> sortedSets;
    private readonly IntObjectHashMap<SortedNumericEntry> sortedNumerics;
    private readonly IntObjectHashMap<DocValuesSkipperEntry> skippers;
    private readonly IndexInput data;
    private readonly IndexInput skipIndexData;
    // Sparse-field presence (IndexedDISI) file. Null for pre-VERSION_DISI_SEPARATE_FILE segments,
    // which still keep the IndexedDISI in .dvd.
    private readonly IndexInput disiData;
    private readonly int maxDoc;
    private int version = -1;
    private readonly bool merging;
    /// <summary>
    /// expert: instantiates a new reader
    /// </summary>
    internal Lucene90DocValuesProducer(SegmentReadState state, string dataCodec, string dataExtension, string metaCodec, string metaExtension, string skipIndexCodec, string skipIndexExtension, string disiCodec, string disiExtension)
    {
        string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, metaExtension);
        this.maxDoc = state.segmentInfo.MaxDoc();
        numerics = new IntObjectHashMap<NumericEntry>();
        binaries = new IntObjectHashMap<BinaryEntry>();
        sorted = new IntObjectHashMap<SortedEntry>();
        sortedSets = new IntObjectHashMap<SortedSetEntry>();
        sortedNumerics = new IntObjectHashMap<SortedNumericEntry>();
        skippers = new IntObjectHashMap<DocValuesSkipperEntry>();
        merging = false;
        // read in the entries from the metadata file.
        using (Lucene.Store.ChecksumIndexInput @in = state.directory.OpenChecksumInput(metaName))
        {
            Exception priorE = null;
            try
            {
                version = CodecUtil.CheckIndexHeader(@in, metaCodec, Lucene90DocValuesFormat.VERSION_START, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                ReadFields(@in, state.fieldInfos);
                if (version < Lucene90DocValuesFormat.VERSION_SKIPPER_MAX_VALUE_COUNT)
                {
                    InferMaxValueCounts(state.fieldInfos);
                }
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(@in, priorE);
            }
        }

        string dataName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dataExtension);
        // Doc-values have a forward-only access pattern
        this.data = state.directory.OpenInput(dataName, state.context.WithHints(FileTypeHint.DATA));
        try
        {
            int version2 = CodecUtil.CheckIndexHeader(data, dataCodec, Lucene90DocValuesFormat.VERSION_START, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (version != version2)
            {
                throw new Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + version + ", data=" + version2, data);
            }

            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(data);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, data);
            throw;
        }

        if (version >= Lucene90DocValuesFormat.VERSION_SKIPPER_SEPARATE_FILE)
        {
            IndexInput skipIn = null;
            try
            {
                string skipIndexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, skipIndexExtension);
                skipIn = state.directory.OpenInput(skipIndexName, state.context.WithHints(FileTypeHint.INDEX));
                int skipVersion = CodecUtil.CheckIndexHeader(skipIn, skipIndexCodec, Lucene90DocValuesFormat.VERSION_SKIPPER_SEPARATE_FILE, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                if (version != skipVersion)
                {
                    throw new Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + version + ", skipIndex=" + skipVersion, skipIn);
                }

                CodecUtil.RetrieveChecksum(skipIn);
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, data, skipIn);
                throw;
            }

            this.skipIndexData = skipIn;
        }
        else
        {
            this.skipIndexData = null;
        }

        if (version >= Lucene90DocValuesFormat.VERSION_DISI_SEPARATE_FILE)
        {
            IndexInput disiIn = null;
            try
            {
                string disiName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, disiExtension);
                disiIn = state.directory.OpenInput(disiName, state.context.WithHints(FileTypeHint.INDEX));
                int disiVersion = CodecUtil.CheckIndexHeader(disiIn, disiCodec, Lucene90DocValuesFormat.VERSION_DISI_SEPARATE_FILE, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                if (version != disiVersion)
                {
                    throw new Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + version + ", disi=" + disiVersion, disiIn);
                }

                CodecUtil.RetrieveChecksum(disiIn);
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, data, skipIndexData, disiIn);
                throw;
            }

            this.disiData = disiIn;
        }
        else
        {
            this.disiData = null;
        }
    }

    // Used for cloning
    private Lucene90DocValuesProducer(IntObjectHashMap<NumericEntry> numerics, IntObjectHashMap<BinaryEntry> binaries, IntObjectHashMap<SortedEntry> sorted, IntObjectHashMap<SortedSetEntry> sortedSets, IntObjectHashMap<SortedNumericEntry> sortedNumerics, IntObjectHashMap<DocValuesSkipperEntry> skippers, IndexInput data, IndexInput skipIndexData, IndexInput disiData, int maxDoc, int version, bool merging)
    {
        this.numerics = numerics;
        this.binaries = binaries;
        this.sorted = sorted;
        this.sortedSets = sortedSets;
        this.sortedNumerics = sortedNumerics;
        this.skippers = skippers;
        this.data = data.Clone();
        this.skipIndexData = skipIndexData != null ? skipIndexData.Clone() : null;
        this.disiData = disiData != null ? disiData.Clone() : null;
        this.maxDoc = maxDoc;
        this.version = version;
        this.merging = merging;
    }

    public override DocValuesProducer GetMergeInstance()
    {
        return new Lucene90DocValuesProducer(numerics, binaries, sorted, sortedSets, sortedNumerics, skippers, data, skipIndexData, disiData, maxDoc, version, true);
    }

    /// <summary>
    /// Builds a sparse field's {@link IndexedDISI}.
    ///
    /// <p>Since {@link Lucene90DocValuesFormat#VERSION_DISI_SEPARATE_FILE} the bytes live in the
    /// {@code .dvp} file; for older segments they are inline in {@code .dvd}. The offset, length and
    /// shape are read from the metadata in both cases.
    /// </summary>
    private IndexedDISI NewIndexedDISI(long docsWithFieldOffset, long docsWithFieldLength, short jumpTableEntryCount, byte denseRankPower, long numValues)
    {
        IndexInput @in = disiData != null ? disiData : data;
        return new IndexedDISI(@in, docsWithFieldOffset, docsWithFieldLength, jumpTableEntryCount, denseRankPower, numValues);
    }

    private void InferMaxValueCounts(FieldInfos fieldInfos)
    {
        foreach (var cursor in skippers)
        {
            DocValuesSkipperEntry entry = cursor.value;
            if (entry.maxValueCount == -1 && entry.docCount != 0)
            {
                int fieldNumber = cursor.key;
                FieldInfo info = fieldInfos.FieldInfo(fieldNumber);
                int inferredMaxValueCount = -1;
                if (info != null)
                {
                    switch (info.GetDocValuesType())
                    {
                        case NUMERIC:
                        case SORTED:
                            inferredMaxValueCount = 1;

                            break;
                        case SORTED_NUMERIC:
                        {
                            SortedNumericEntry sne = sortedNumerics[fieldNumber];
                            if (sne != null && sne.numValues == sne.numDocsWithField)
                            {
                                inferredMaxValueCount = 1;
                            }
                        }

                            break;
                        case SORTED_SET:
                        {
                            SortedSetEntry sse = sortedSets[fieldNumber];
                            if (sse != null)
                            {
                                if (sse.singleValueEntry != null)
                                {
                                    inferredMaxValueCount = 1;
                                }
                                else if (sse.ordsEntry != null && sse.ordsEntry.numValues == sse.ordsEntry.numDocsWithField)
                                {
                                    inferredMaxValueCount = 1;
                                }
                            }
                        }

                            break;
                        default:
                        {
                        }

                            break;
                    }
                }

                if (inferredMaxValueCount != -1)
                {
                    skippers.Put(fieldNumber, new DocValuesSkipperEntry(entry.offset, entry.length, entry.minValue, entry.maxValue, entry.docCount, entry.maxDocId, inferredMaxValueCount));
                }
            }
        }
    }

    private void ReadFields(IndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            byte type = meta.ReadByte();
            DocValuesSkipperEntry skipper = null;
            if (info.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
            {
                skipper = ReadDocValueSkipperMeta(meta);
                skippers.Put(info.number, skipper);
            }

            if (type == Lucene90DocValuesFormat.NUMERIC)
            {
                numerics.Put(info.number, ReadNumeric(meta, skipper));
            }
            else if (type == Lucene90DocValuesFormat.BINARY)
            {
                binaries.Put(info.number, ReadBinary(meta));
            }
            else if (type == Lucene90DocValuesFormat.SORTED)
            {
                sorted.Put(info.number, ReadSorted(meta, skipper));
            }
            else if (type == Lucene90DocValuesFormat.SORTED_SET)
            {
                sortedSets.Put(info.number, ReadSortedSet(meta, skipper));
            }
            else if (type == Lucene90DocValuesFormat.SORTED_NUMERIC)
            {
                sortedNumerics.Put(info.number, ReadSortedNumeric(meta, skipper));
            }
            else
            {
                throw new Lucene.Index.CorruptIndexException("invalid type: " + type, meta);
            }
        }
    }

    private NumericEntry ReadNumeric(IndexInput meta, DocValuesSkipperEntry skipper)
    {
        NumericEntry entry = new NumericEntry();
        ReadNumeric(meta, entry, skipper);
        return entry;
    }

    private DocValuesSkipperEntry ReadDocValueSkipperMeta(IndexInput meta)
    {
        long offset = meta.ReadLong();
        long length = meta.ReadLong();
        long maxValue = meta.ReadLong();
        long minValue = meta.ReadLong();
        int docCount = meta.ReadInt();
        int maxDocID = meta.ReadInt();
        int maxValueCount;
        if (version >= Lucene90DocValuesFormat.VERSION_SKIPPER_MAX_VALUE_COUNT)
        {
            maxValueCount = meta.ReadInt();
        }
        else
        {
            maxValueCount = docCount == 0 ? 0 : -1;
        }

        return new DocValuesSkipperEntry(offset, length, minValue, maxValue, docCount, maxDocID, maxValueCount);
    }

    private void ReadNumeric(IndexInput meta, NumericEntry entry, DocValuesSkipperEntry skipper)
    {
        entry.docsWithFieldOffset = meta.ReadLong();
        if (entry.docsWithFieldOffset == -3)
        {
            if (version < Lucene90DocValuesFormat.VERSION_VALUES_FROM_SKIPPER || skipper == null || skipper.docCount != maxDoc || skipper.maxValueCount != 1)
            {
                throw new Lucene.Index.CorruptIndexException("values can only be read from a dense single-valued skip index", meta);
            }

            entry.valuesSkipper = skipper;
        }

        entry.docsWithFieldLength = meta.ReadLong();
        entry.jumpTableEntryCount = meta.ReadShort();
        entry.denseRankPower = meta.ReadByte();
        entry.numValues = meta.ReadLong();
        int tableSize = meta.ReadInt();
        if (tableSize > 256)
        {
            throw new Lucene.Index.CorruptIndexException("invalid table size: " + tableSize, meta);
        }

        if (tableSize >= 0)
        {
            entry.table = new long[tableSize];
            for (int i = 0; i < tableSize; ++i)
            {
                entry.table[i] = meta.ReadLong();
            }
        }

        if (tableSize < -1)
        {
            entry.blockShift = -2 - tableSize;
        }
        else
        {
            entry.blockShift = -1;
        }

        entry.bitsPerValue = meta.ReadByte();
        entry.minValue = meta.ReadLong();
        entry.gcd = meta.ReadLong();
        entry.valuesOffset = meta.ReadLong();
        entry.valuesLength = meta.ReadLong();
        entry.valueJumpTableOffset = meta.ReadLong();
    }

    private BinaryEntry ReadBinary(IndexInput meta)
    {
        BinaryEntry entry = new BinaryEntry();
        entry.dataOffset = meta.ReadLong();
        entry.dataLength = meta.ReadLong();
        entry.docsWithFieldOffset = meta.ReadLong();
        entry.docsWithFieldLength = meta.ReadLong();
        entry.jumpTableEntryCount = meta.ReadShort();
        entry.denseRankPower = meta.ReadByte();
        entry.numDocsWithField = meta.ReadInt();
        entry.minLength = meta.ReadInt();
        entry.maxLength = meta.ReadInt();
        if (entry.minLength < entry.maxLength)
        {
            entry.addressesOffset = meta.ReadLong();
            // Old count of uncompressed addresses
            long numAddresses = entry.numDocsWithField + 1L;
            int blockShift = meta.ReadVInt();
            entry.addressesMeta = DirectMonotonicReader.LoadMeta(meta, numAddresses, blockShift);
            entry.addressesLength = meta.ReadLong();
        }

        return entry;
    }

    private SortedEntry ReadSorted(IndexInput meta, DocValuesSkipperEntry skipper)
    {
        SortedEntry entry = new SortedEntry();
        entry.ordsEntry = new NumericEntry();
        ReadNumeric(meta, entry.ordsEntry, skipper);
        entry.termsDictEntry = new TermsDictEntry();
        ReadTermDict(meta, entry.termsDictEntry);
        return entry;
    }

    private SortedSetEntry ReadSortedSet(IndexInput meta, DocValuesSkipperEntry skipper)
    {
        SortedSetEntry entry = new SortedSetEntry();
        byte multiValued = meta.ReadByte();
        switch (multiValued)
        {
            case 0:
                entry.singleValueEntry = ReadSorted(meta, skipper);
                return entry;
            case 1:
                break;
            default:
                throw new Lucene.Index.CorruptIndexException("Invalid multiValued flag: " + multiValued, meta);
                break;
        }

        entry.ordsEntry = new SortedNumericEntry();
        ReadSortedNumeric(meta, entry.ordsEntry, skipper);
        entry.termsDictEntry = new TermsDictEntry();
        ReadTermDict(meta, entry.termsDictEntry);
        return entry;
    }

    private static void ReadTermDict(IndexInput meta, TermsDictEntry entry)
    {
        entry.termsDictSize = meta.ReadVLong();
        int blockShift = meta.ReadInt();
        long addressesSize = (entry.termsDictSize + (1L << Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT) - 1) >>> Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
        entry.termsAddressesMeta = DirectMonotonicReader.LoadMeta(meta, addressesSize, blockShift);
        entry.maxTermLength = meta.ReadInt();
        entry.maxBlockLength = meta.ReadInt();
        entry.termsDataOffset = meta.ReadLong();
        entry.termsDataLength = meta.ReadLong();
        entry.termsAddressesOffset = meta.ReadLong();
        entry.termsAddressesLength = meta.ReadLong();
        entry.termsDictIndexShift = meta.ReadInt();
        long indexSize = (entry.termsDictSize + (1L << entry.termsDictIndexShift) - 1) >>> entry.termsDictIndexShift;
        entry.termsIndexAddressesMeta = DirectMonotonicReader.LoadMeta(meta, 1 + indexSize, blockShift);
        entry.termsIndexOffset = meta.ReadLong();
        entry.termsIndexLength = meta.ReadLong();
        entry.termsIndexAddressesOffset = meta.ReadLong();
        entry.termsIndexAddressesLength = meta.ReadLong();
    }

    private SortedNumericEntry ReadSortedNumeric(IndexInput meta, DocValuesSkipperEntry skipper)
    {
        SortedNumericEntry entry = new SortedNumericEntry();
        ReadSortedNumeric(meta, entry, skipper);
        return entry;
    }

    private SortedNumericEntry ReadSortedNumeric(IndexInput meta, SortedNumericEntry entry, DocValuesSkipperEntry skipper)
    {
        ReadNumeric(meta, entry, skipper);
        entry.numDocsWithField = meta.ReadInt();
        if (entry.numDocsWithField != entry.numValues)
        {
            entry.addressesOffset = meta.ReadLong();
            int blockShift = meta.ReadVInt();
            entry.addressesMeta = DirectMonotonicReader.LoadMeta(meta, entry.numDocsWithField + 1, blockShift);
            entry.addressesLength = meta.ReadLong();
        }

        return entry;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(data, skipIndexData, disiData);
    }

    private record DocValuesSkipperEntry(long offset, long length, long minValue, long maxValue, int docCount, int maxDocId, int maxValueCount)
    {
    }

    // Cached VectorizationProvider instance to avoid repeated stack walks in ensureCaller()
    private static readonly DocValuesRangeSupport DOC_VALUES_RANGE_SUPPORT = VectorizationProvider.GetInstance() .GetDocValuesRangeSupport();
    private static readonly DocValuesBulkDecodeSupport DOC_VALUES_BULK_DECODE_SUPPORT = VectorizationProvider.GetInstance() .GetDocValuesBulkDecodeSupport();
    internal static void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        DOC_VALUES_RANGE_SUPPORT.RangeIntoBitSet(values, fromDoc, toDoc, minValue, maxValue, bitSet, offset);
    }

    /// <summary>
    /// Transforms query bounds {@code [minValue, maxValue]} into the encoded domain where stored
    /// values satisfy {@code stored = raw * mul + delta}. Returns {@code {encodedMin, encodedMax}} or
    /// {@code null} if the range is empty (no raw value can match).
    /// </summary>
    internal static long[] TransformGcdBounds(long minValue, long maxValue, long mul, long delta, int bitsPerValue)
    {
        if (Asserts.Enabled && !(mul > 0))
            throw new InvalidOperationException("mul>0");
        if (maxValue < delta)
        {
            return null;
        }

        if (Asserts.Enabled && !(CanTransformGcdBounds(minValue, maxValue, delta, bitsPerValue)))
            throw new InvalidOperationException("CanTransformGcdBounds(minValue,maxValue,delta,bitsPerValue)");
        long encodedMin = minValue <= delta ? 0 : MathUtils.CeilDiv(minValue - delta, mul);
        long encodedMax = maxValue == long.MaxValue ? long.MaxValue : MathUtils.FloorDiv(maxValue - delta, mul);
        if (encodedMin > encodedMax)
        {
            return null;
        }

        return new long[] { encodedMin, encodedMax };
    }

    /// <summary>
    /// Checks whether query bounds can be safely transformed to encoded bounds.
    /// </summary>
    internal static bool CanTransformGcdBounds(long minValue, long maxValue, long delta, int bitsPerValue)
    {
        if (maxValue < delta || delta >= 0)
        {
            return true;
        }

        long highestSafeBound = long.MaxValue + delta;
        bool lowerSafe = minValue <= delta || minValue <= highestSafeBound;
        bool upperSafe = maxValue <= highestSafeBound || (maxValue == long.MaxValue && bitsPerValue < (sizeof(long) * 8));
        return lowerSafe && upperSafe;
    }

    /// <summary>
    /// Maps the raw query bounds {@code [minValue, maxValue]} into the encoded domain and runs the
    /// SIMD range scan directly on packed values.
    /// </summary>
    private static void RangeGcdDeltaIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, long mul, long delta, int bitsPerValue, FixedBitSet bitSet, int offset)
    {
        long[] bounds = TransformGcdBounds(minValue, maxValue, mul, delta, bitsPerValue);
        if (bounds != null)
        {
            RangeIntoBitSet(values, fromDoc, toDoc, bounds[0], bounds[1], bitSet, offset);
        }
    }

    private static int FixedCardinality(SortedNumericEntry entry, DocValuesSkipperEntry skipperEntry)
    {
        if (skipperEntry == null || skipperEntry.maxValueCount <= 1 || entry.numDocsWithField == 0 || entry.numValues % entry.numDocsWithField != 0)
        {
            return -1;
        }

        long cardinality = entry.numValues / entry.numDocsWithField;
        if (cardinality > int.MaxValue || cardinality != skipperEntry.maxValueCount)
        {
            return -1;
        }

        return (int)(cardinality);
    }

    private static bool SortedNumericMatchesRange(Lucene.Util.LongValues values, long start, long end, long minValue, long maxValue)
    {
        for (long valueOffset = start; valueOffset < end; valueOffset++)
        {
            long value = values[valueOffset];
            if (value >= minValue)
            {
                return value <= maxValue;
            }
        }

        return false;
    }

    private static bool CanBulkDecodeByteAligned(NumericEntry entry)
    {
        return entry.blockShift < 0 && entry.bitsPerValue > 0 && (entry.bitsPerValue & 0x07) == 0;
    }

    private static bool IsContiguous(int size, int[] docs, int docsOffset)
    {
        return size == 0 || docs[docsOffset + size - 1] - docs[docsOffset] == size - 1;
    }

    private static int PaddingBytesNeededForBulkDecode(int bitsPerValue)
    {
        if (bitsPerValue == 24)
        {
            return 1;
        }
        else if (bitsPerValue == 40 || bitsPerValue == 48 || bitsPerValue == 56)
        {
            return sizeof(long) - bitsPerValue / (sizeof(byte) * 8);
        }

        return 0;
    }

    private static byte[] BulkDecodeByteAlignedValues(RandomAccessInput slice, NumericEntry entry, int size, int[] docs, int docsOffset, long[] values, int valuesOffset, byte[] bytes)
    {
        if (CanBulkDecodeByteAligned(entry) == false || IsContiguous(size, docs, docsOffset) == false)
        {
            return null;
        }

        int bytesPerValue = entry.bitsPerValue / (sizeof(byte) * 8);
        long byteCountLong = (long)(size) * bytesPerValue;
        if (byteCountLong > int.MaxValue)
        {
            return null;
        }

        int byteCount = (int)(byteCountLong);
        int readByteCount = byteCount == 0 ? 0 : byteCount + PaddingBytesNeededForBulkDecode(entry.bitsPerValue);
        long offset = byteCount == 0 ? 0 : (long)(docs[docsOffset]) * bytesPerValue;
        if (offset + readByteCount > slice.Length())
        {
            return null;
        }

        if (bytes.Length < readByteCount)
        {
            bytes = new byte[readByteCount];
        }

        if (byteCount != 0)
        {
            slice.ReadBytes(offset, bytes, 0, readByteCount);
            DOC_VALUES_BULK_DECODE_SUPPORT.DecodeByteAligned(bytes, 0, entry.bitsPerValue, values, valuesOffset, size);
        }

        return bytes;
    }

    private static void ApplyTable(long[] values, int valuesOffset, long[] table, int size)
    {
        for (int i = valuesOffset, end = valuesOffset + size; i < end; i++)
        {
            values[i] = table[(int)(values[i])];
        }
    }

    private static void ApplyGcdDelta(long[] values, int valuesOffset, long mul, long delta, int size)
    {
        for (int i = valuesOffset, end = valuesOffset + size; i < end; i++)
        {
            values[i] = mul * values[i] + delta;
        }
    }

    private class NumericEntry
    {
        internal long[] table;
        internal int blockShift;
        internal byte bitsPerValue;
        internal long docsWithFieldOffset;
        internal long docsWithFieldLength;
        internal short jumpTableEntryCount;
        internal byte denseRankPower;
        internal long numValues;
        internal long minValue;
        internal long gcd;
        internal long valuesOffset;
        internal long valuesLength;
        // -1 if no jump-table
        internal long valueJumpTableOffset;
        // non-null if values are read from the skip index
        internal DocValuesSkipperEntry valuesSkipper;
    }

    private class BinaryEntry
    {
        internal long dataOffset;
        internal long dataLength;
        internal long docsWithFieldOffset;
        internal long docsWithFieldLength;
        internal short jumpTableEntryCount;
        internal byte denseRankPower;
        internal int numDocsWithField;
        internal int minLength;
        internal int maxLength;
        internal long addressesOffset;
        internal long addressesLength;
        internal DirectMonotonicReader.Meta addressesMeta;
    }

    private class TermsDictEntry
    {
        internal long termsDictSize;
        internal DirectMonotonicReader.Meta termsAddressesMeta;
        internal int maxTermLength;
        internal long termsDataOffset;
        internal long termsDataLength;
        internal long termsAddressesOffset;
        internal long termsAddressesLength;
        internal int termsDictIndexShift;
        internal DirectMonotonicReader.Meta termsIndexAddressesMeta;
        internal long termsIndexOffset;
        internal long termsIndexLength;
        internal long termsIndexAddressesOffset;
        internal long termsIndexAddressesLength;
        internal int maxBlockLength;
    }

    private class SortedEntry
    {
        internal NumericEntry ordsEntry;
        internal TermsDictEntry termsDictEntry;
    }

    private class SortedSetEntry
    {
        internal SortedEntry singleValueEntry;
        internal SortedNumericEntry ordsEntry;
        internal TermsDictEntry termsDictEntry;
    }

    private class SortedNumericEntry : NumericEntry
    {
        internal int numDocsWithField;
        internal DirectMonotonicReader.Meta addressesMeta;
        internal long addressesOffset;
        internal long addressesLength;
    }

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        NumericEntry entry = numerics[field.number];
        return GetNumeric(entry);
    }

    private abstract class DenseNumericDocValues : NumericDocValues
    {
        internal readonly int maxDoc;
        internal int doc = -1;
        internal DenseNumericDocValues(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        public override int DocIDRunEnd()
        {
            return maxDoc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }
    }

    private abstract class SparseNumericDocValues : NumericDocValues
    {
        internal readonly IndexedDISI disi;
        internal SparseNumericDocValues(IndexedDISI disi)
        {
            this.disi = disi;
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return disi.AdvanceExact(target);
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            disi.IntoBitSet(upTo, bitSet, offset);
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        public override int DocIDRunEnd()
        {
            return disi.DocIDRunEnd();
        }
    }

    private Util.LongValues GetDirectReaderInstance(RandomAccessInput slice, int bitsPerValue, long offset, long numValues)
    {
        if (merging)
        {
            return DirectReader.GetMergeInstance(slice, bitsPerValue, offset, numValues);
        }
        else
        {
            return DirectReader.GetInstance(slice, bitsPerValue, offset);
        }
    }

    /// <summary>
    /// Dense values read from a skip index whose intervals each hold a single value and together cover
    /// all documents.
    /// </summary>
    private sealed class SkipperNumericDocValues : DenseNumericDocValues
    {
        private readonly DocValuesSkipper skipper;

        internal SkipperNumericDocValues(Lucene90DocValuesProducer parent, DocValuesSkipperEntry skipperEntry) : base(parent.maxDoc)
        {
            this.skipper = parent.GetSkipper(skipperEntry);
        }

        /// <summary>
        /// Positions the skipper on the interval that contains {@code target}.
        /// </summary>
        private void PositionSkipper(int target)
        {
            if (target > skipper.MaxDocID(0))
            {
                skipper.Advance(target);
            }

            if (Asserts.Enabled && !(skipper.MinDocID(0) <= target && target <= skipper.MaxDocID(0)))
                throw new InvalidOperationException("skipper.MinDocID(0)<=target&&target<=skipper.MaxDocID(0)");
            if (Asserts.Enabled && !(skipper.MinValue(0) == skipper.MaxValue(0)))
                throw new InvalidOperationException("skipper.MinValue(0)==skipper.MaxValue(0)");
        }

        public override long LongValue()
        {
            PositionSkipper(doc);
            return skipper.MinValue(0);
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            for (int i = 0; i < size;)
            {
                int target = docs[docsOffset + i];
                PositionSkipper(target);
                int intervalEnd = skipper.MaxDocID(0);
                // docs are sorted without duplicates, so at most this many of them are in the interval
                int end = i + Math.Min(size - i, intervalEnd - target + 1);
                if (docs[docsOffset + end - 1] > intervalEnd)
                {
                    end = i + 1;
                    while (docs[docsOffset + end] <= intervalEnd)
                    {
                        end++;
                    }
                }

                DummyArrays.Fill(values, valuesOffset + i, valuesOffset + end, skipper.MinValue(0));
                i = end;
            }

            if (size != 0)
            {
                doc = docs[docsOffset + size - 1];
            }
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            for (int d = fromDoc; d < toDoc;)
            {
                PositionSkipper(d);
                int intervalEnd = Math.Min(skipper.MaxDocID(0) + 1, toDoc);
                long value = skipper.MinValue(0);
                if (value >= minValue && value <= maxValue)
                {
                    bitSet.Set(d - offset, intervalEnd - offset);
                }

                d = intervalEnd;
            }
        }
    }

    private NumericDocValues GetNumeric(NumericEntry entry)
    {
        if (entry.docsWithFieldOffset == -2)
        {
            // empty
            return DocValues.EmptyNumeric();
        }
        else if (entry.docsWithFieldOffset == -3)
        {
            // dense, values read from the skip index
            return new SkipperNumericDocValues(this, entry.valuesSkipper);
        }
        else if (entry.docsWithFieldOffset == -1)
        {
            // dense
            if (entry.bitsPerValue == 0)
            {
                return new AnonymousDenseNumericDocValues(maxDoc, entry);
            }
            else
            {
                RandomAccessInput slice = data.RandomAccessSlice(entry.valuesOffset, entry.valuesLength);
                // Prefetch the first page of data. Following pages are expected to get prefetched through
                // read-ahead.
                if (slice.Length() > 0)
                {
                    slice.Prefetch(0, 1);
                }

                if (entry.blockShift >= 0)
                {
                    // dense but split into blocks of different bits per value
                    return new AnonymousDenseNumericDocValues1(this, maxDoc, entry, slice);
                }
                else
                {
                    Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
                    if (entry.table != null)
                    {
                        long[] table = entry.table;
                        return new AnonymousDenseNumericDocValues2(maxDoc, table, values, slice, entry);
                    }
                    else if (entry.gcd == 1 && entry.minValue == 0)
                    {
                        // Common case for ordinals, which are encoded as numerics
                        return new AnonymousDenseNumericDocValues3(maxDoc, values, slice, entry);
                    }
                    else
                    {
                        long mul = entry.gcd;
                        long delta = entry.minValue;
                        return new AnonymousDenseNumericDocValues4(maxDoc, mul, values, delta, slice, entry);
                    }
                }
            }
        }
        else
        {
            // sparse
            IndexedDISI disi = NewIndexedDISI(entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numValues);
            if (entry.bitsPerValue == 0)
            {
                return new AnonymousSparseNumericDocValues(disi, entry);
            }
            else
            {
                RandomAccessInput slice = data.RandomAccessSlice(entry.valuesOffset, entry.valuesLength);
                // Prefetch the first page of data. Following pages are expected to get prefetched through
                // read-ahead.
                if (slice.Length() > 0)
                {
                    slice.Prefetch(0, 1);
                }

                if (entry.blockShift >= 0)
                {
                    // sparse and split into blocks of different bits per value
                    return new AnonymousSparseNumericDocValues1(this, disi, entry, slice);
                }
                else
                {
                    Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
                    if (entry.table != null)
                    {
                        long[] table = entry.table;
                        return new AnonymousSparseNumericDocValues2(disi, table, values);
                    }
                    else if (entry.gcd == 1 && entry.minValue == 0)
                    {
                        return new AnonymousSparseNumericDocValues3(disi, values);
                    }
                    else
                    {
                        long mul = entry.gcd;
                        long delta = entry.minValue;
                        return new AnonymousSparseNumericDocValues4(disi, mul, values, delta);
                    }
                }
            }
        }
    }

    private sealed class AnonymousDenseNumericDocValues : DenseNumericDocValues
    {
        public override long LongValue()
        {
            return entry.minValue;
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            DummyArrays.Fill(values, valuesOffset, valuesOffset + size, entry.minValue);
            if (size != 0)
            {
                doc = docs[docsOffset + size - 1];
            }
        }

        private readonly int maxDoc;
        private readonly NumericEntry entry;
        public AnonymousDenseNumericDocValues(int maxDoc, NumericEntry entry) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.entry = entry;
        }
    }

    private sealed class AnonymousDenseNumericDocValues1 : DenseNumericDocValues
    {
        internal readonly VaryingBPVReader vBPVReader;
        public override long LongValue()
        {
            return vBPVReader.GetLongValue(doc);
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            // Delegate to help performance: when the super call inlines, calls to
            // #advanceExact/#longValue become monomorphic.
            base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
        }

        private readonly int maxDoc;
        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNumericDocValues1(Lucene90DocValuesProducer pclass, int maxDoc, NumericEntry entry, RandomAccessInput slice) : base(maxDoc)
        {
            vBPVReader = new VaryingBPVReader(pclass, entry, slice);
            this.maxDoc = maxDoc;
            this.entry = entry;
            this.slice = slice;
        }
    }

    private sealed class AnonymousDenseNumericDocValues2 : DenseNumericDocValues
    {
        private byte[] bulkBytes = new byte[0];
        public override long LongValue()
        {
            return table[(int)(values[doc])];
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            byte[] bytes = BulkDecodeByteAlignedValues(slice, entry, size, docs, docsOffset, values, valuesOffset, bulkBytes);
            if (bytes == null)
            {
                base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
            }
            else
            {
                ApplyTable(values, valuesOffset, table, size);
                bulkBytes = bytes;
                if (size != 0)
                {
                    doc = docs[docsOffset + size - 1];
                }
            }
        }

        private readonly int maxDoc;
        private readonly long[] table;
        private readonly Lucene.Util.LongValues values;
        private readonly RandomAccessInput slice;
        private readonly NumericEntry entry;
        public AnonymousDenseNumericDocValues2(int maxDoc, long[] table, Lucene.Util.LongValues values, RandomAccessInput slice, NumericEntry entry) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.table = table;
            this.values = values;
            this.slice = slice;
            this.entry = entry;
        }
    }

    private sealed class AnonymousDenseNumericDocValues3 : DenseNumericDocValues
    {
        private byte[] bulkBytes = new byte[0];
        public override long LongValue()
        {
            return values[doc];
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            byte[] bytes = BulkDecodeByteAlignedValues(slice, entry, size, docs, docsOffset, values, valuesOffset, bulkBytes);
            if (bytes == null)
            {
                base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
            }
            else
            {
                bulkBytes = bytes;
                if (size != 0)
                {
                    doc = docs[docsOffset + size - 1];
                }
            }
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            // Bulk range evaluation via DocValuesRangeSupport
            Lucene90DocValuesProducer.RangeIntoBitSet(values, fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }

        private readonly int maxDoc;
        private readonly Lucene.Util.LongValues values;
        private readonly RandomAccessInput slice;
        private readonly NumericEntry entry;
        public AnonymousDenseNumericDocValues3(int maxDoc, Lucene.Util.LongValues values, RandomAccessInput slice, NumericEntry entry) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.values = values;
            this.slice = slice;
            this.entry = entry;
        }
    }

    private sealed class AnonymousDenseNumericDocValues4 : DenseNumericDocValues
    {
        private byte[] bulkBytes = new byte[0];
        private Lucene.Util.LongValues decodedValues;

        public override long LongValue()
        {
            return mul * values[doc] + delta;
        }

        public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
        {
            byte[] bytes = BulkDecodeByteAlignedValues(slice, entry, size, docs, docsOffset, values, valuesOffset, bulkBytes);
            if (bytes == null)
            {
                base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
            }
            else
            {
                ApplyGcdDelta(values, valuesOffset, mul, delta, size);
                bulkBytes = bytes;
                if (size != 0)
                {
                    doc = docs[docsOffset + size - 1];
                }
            }
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            if (CanTransformGcdBounds(minValue, maxValue, delta, entry.bitsPerValue))
            {
                Lucene90DocValuesProducer.RangeGcdDeltaIntoBitSet(values, fromDoc, toDoc, minValue, maxValue, mul, delta, entry.bitsPerValue, bitSet, offset);
            }
            else
            {
                if (decodedValues == null)
                {
                    decodedValues = new AnonymousLongValues5(values, mul, delta);
                }

                Lucene90DocValuesProducer.RangeIntoBitSet(decodedValues, fromDoc, toDoc, minValue, maxValue, bitSet, offset);
            }
        }

        private sealed class AnonymousLongValues5(Lucene.Util.LongValues values, long mul, long delta) : Lucene.Util.LongValues
        {
            public override long Get(long index)
            {
                return mul * values.Get(index) + delta;
            }
        }

        private readonly int maxDoc;
        private readonly long mul;
        private readonly Lucene.Util.LongValues values;
        private readonly long delta;
        private readonly RandomAccessInput slice;
        private readonly NumericEntry entry;
        public AnonymousDenseNumericDocValues4(int maxDoc, long mul, Lucene.Util.LongValues values, long delta, RandomAccessInput slice, NumericEntry entry) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.mul = mul;
            this.values = values;
            this.delta = delta;
            this.slice = slice;
            this.entry = entry;
        }
    }

    private sealed class AnonymousSparseNumericDocValues : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return entry.minValue;
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly NumericEntry entry;
        public AnonymousSparseNumericDocValues(Lucene.Codecs.Lucene90.IndexedDISI disi, NumericEntry entry) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
        }
    }

    private sealed class AnonymousSparseNumericDocValues1 : SparseNumericDocValues
    {
        internal readonly VaryingBPVReader vBPVReader;
        public override long LongValue()
        {
            int index = disi.Index();
            return vBPVReader.GetLongValue(index);
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNumericDocValues1(Lucene90DocValuesProducer pclass, Lucene.Codecs.Lucene90.IndexedDISI disi, NumericEntry entry, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
            this.slice = slice;
            vBPVReader = new VaryingBPVReader(pclass, entry, slice);
        }
    }

    private sealed class AnonymousSparseNumericDocValues2 : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return table[(int)(values[disi.Index()])];
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly long[] table;
        private readonly Lucene.Util.LongValues values;
        public AnonymousSparseNumericDocValues2(Lucene.Codecs.Lucene90.IndexedDISI disi, long[] table, Lucene.Util.LongValues values) : base(disi)
        {
            this.disi = disi;
            this.table = table;
            this.values = values;
        }
    }

    private sealed class AnonymousSparseNumericDocValues3 : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return values[disi.Index()];
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly Lucene.Util.LongValues values;
        public AnonymousSparseNumericDocValues3(Lucene.Codecs.Lucene90.IndexedDISI disi, Lucene.Util.LongValues values) : base(disi)
        {
            this.disi = disi;
            this.values = values;
        }
    }

    private sealed class AnonymousSparseNumericDocValues4 : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return mul * values[disi.Index()] + delta;
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly long mul;
        private readonly Lucene.Util.LongValues values;
        private readonly long delta;
        public AnonymousSparseNumericDocValues4(Lucene.Codecs.Lucene90.IndexedDISI disi, long mul, Lucene.Util.LongValues values, long delta) : base(disi)
        {
            this.disi = disi;
            this.mul = mul;
            this.values = values;
            this.delta = delta;
        }
    }

    private Lucene.Util.LongValues GetNumericValues(NumericEntry entry)
    {
        if (entry.bitsPerValue == 0)
        {
            return new AnonymousLuceneUtilLongValues(entry);
        }
        else
        {
            RandomAccessInput slice = data.RandomAccessSlice(entry.valuesOffset, entry.valuesLength);
            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (slice.Length() > 0)
            {
                slice.Prefetch(0, 1);
            }

            if (entry.blockShift >= 0)
            {
                return new AnonymousLuceneUtilLongValues1(this, entry, slice);
            }
            else
            {
                Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
                if (entry.table != null)
                {
                    long[] table = entry.table;
                    return new AnonymousLuceneUtilLongValues2(table, values);
                }
                else if (entry.gcd != 1)
                {
                    long gcd = entry.gcd;
                    long minValue = entry.minValue;
                    return new AnonymousLuceneUtilLongValues3(values, gcd, minValue);
                }
                else if (entry.minValue != 0)
                {
                    long minValue = entry.minValue;
                    return new AnonymousLuceneUtilLongValues4(values, minValue);
                }
                else
                {
                    return values;
                }
            }
        }
    }

    private sealed class AnonymousLuceneUtilLongValues : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return entry.minValue;
        }

        private readonly NumericEntry entry;
        public AnonymousLuceneUtilLongValues(NumericEntry entry)
        {
            this.entry = entry;
        }
    }

    private sealed class AnonymousLuceneUtilLongValues1 : Lucene.Util.LongValues
    {
        internal readonly VaryingBPVReader vBPVReader;
        public override long Get(long index)
        {
            try
            {
                return vBPVReader.GetLongValue(index);
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }

        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousLuceneUtilLongValues1(Lucene90DocValuesProducer pclass, NumericEntry entry, RandomAccessInput slice)
        {
            vBPVReader = new VaryingBPVReader(pclass, entry, slice);
            this.entry = entry;
            this.slice = slice;
        }
    }

    private sealed class AnonymousLuceneUtilLongValues2 : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return table[(int)(values[index])];
        }

        private readonly long[] table;
        private readonly Lucene.Util.LongValues values;
        public AnonymousLuceneUtilLongValues2(long[] table, Lucene.Util.LongValues values)
        {
            this.table = table;
            this.values = values;
        }
    }

    private sealed class AnonymousLuceneUtilLongValues3 : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return values[index] * gcd + minValue;
        }

        private readonly Lucene.Util.LongValues values;
        private readonly long gcd;
        private readonly long minValue;
        public AnonymousLuceneUtilLongValues3(Lucene.Util.LongValues values, long gcd, long minValue)
        {
            this.values = values;
            this.gcd = gcd;
            this.minValue = minValue;
        }
    }

    private sealed class AnonymousLuceneUtilLongValues4 : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return values[index] + minValue;
        }

        private readonly Lucene.Util.LongValues values;
        private readonly long minValue;
        public AnonymousLuceneUtilLongValues4(Lucene.Util.LongValues values, long minValue)
        {
            this.values = values;
            this.minValue = minValue;
        }
    }

    private abstract class DenseBinaryDocValues : BinaryDocValues
    {
        internal readonly int maxDoc;
        internal int doc = -1;
        internal DenseBinaryDocValues(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override int DocIDRunEnd()
        {
            return maxDoc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }
    }

    private abstract class SparseBinaryDocValues : BinaryDocValues
    {
        internal readonly IndexedDISI disi;
        internal SparseBinaryDocValues(IndexedDISI disi)
        {
            this.disi = disi;
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return disi.AdvanceExact(target);
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            disi.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return disi.DocIDRunEnd();
        }
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        BinaryEntry entry = binaries[field.number];
        if (entry.docsWithFieldOffset == -2)
        {
            return DocValues.EmptyBinary();
        }

        RandomAccessInput bytesSlice = data.RandomAccessSlice(entry.dataOffset, entry.dataLength);
        // Prefetch the first page of data. Following pages are expected to get prefetched through
        // read-ahead.
        if (bytesSlice.Length() > 0)
        {
            bytesSlice.Prefetch(0, 1);
        }

        if (entry.docsWithFieldOffset == -1)
        {
            // dense
            if (entry.minLength == entry.maxLength)
            {
                // fixed length
                int length = entry.maxLength;
                return new AnonymousDenseBinaryDocValues(maxDoc, length, bytesSlice);
            }
            else
            {
                // variable length
                RandomAccessInput addressesData = this.data.RandomAccessSlice(entry.addressesOffset, entry.addressesLength);
                // Prefetch the first page of data. Following pages are expected to get prefetched through
                // read-ahead.
                if (addressesData.Length() > 0)
                {
                    addressesData.Prefetch(0, 1);
                }

                Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesData, merging);
                return new AnonymousDenseBinaryDocValues1(maxDoc, entry, addresses, bytesSlice);
            }
        }
        else
        {
            // sparse
            IndexedDISI disi = NewIndexedDISI(entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numDocsWithField);
            if (entry.minLength == entry.maxLength)
            {
                // fixed length
                int length = entry.maxLength;
                return new AnonymousSparseBinaryDocValues(disi, length, bytesSlice);
            }
            else
            {
                // variable length
                RandomAccessInput addressesData = this.data.RandomAccessSlice(entry.addressesOffset, entry.addressesLength);
                // Prefetch the first page of data. Following pages are expected to get prefetched through
                // read-ahead.
                if (addressesData.Length() > 0)
                {
                    addressesData.Prefetch(0, 1);
                }

                Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesData);
                return new AnonymousSparseBinaryDocValues1(disi, entry, addresses, bytesSlice);
            }
        }
    }

    private sealed class AnonymousDenseBinaryDocValues : DenseBinaryDocValues
    {
        internal readonly BytesRef bytes;
        public override BytesRef BinaryValue()
        {
            bytesSlice.ReadBytes((long)(doc) * length, bytes.bytes, 0, length);
            return bytes;
        }

        public override void BinaryValues(int size, int[] docs, int docsOffset, BytesRef[] values, int valuesOffset)
        {
            if (size == 0)
            {
                return;
            }

            byte[] bulk = new byte[size * length];
            if (IsContiguous(size, docs, docsOffset))
            {
                bytesSlice.ReadBytes((long)(docs[docsOffset]) * length, bulk, 0, bulk.Length);
            }
            else
            {
                for (int di = docsOffset, bi = 0, end = docsOffset + size; di < end; di++, bi++)
                {
                    bytesSlice.ReadBytes((long)(docs[di]) * length, bulk, bi * length, length);
                }
            }

            for (int i = 0; i < size; i++)
            {
                values[valuesOffset + i] = new BytesRef(bulk, i * length, length);
            }

            doc = docs[docsOffset + size - 1];
        }

        private readonly int maxDoc;
        private readonly // fixed length
        int length;
        private readonly RandomAccessInput bytesSlice;
        public AnonymousDenseBinaryDocValues(int maxDoc, // fixed length
        int length, RandomAccessInput bytesSlice) : base(maxDoc)
        {
            bytes = new BytesRef(new byte[length], 0, length);
            this.maxDoc = maxDoc;
            this.length = length;
            this.bytesSlice = bytesSlice;
        }
    }

    private sealed class AnonymousDenseBinaryDocValues1 : DenseBinaryDocValues
    {
        internal readonly BytesRef bytes;
        public override BytesRef BinaryValue()
        {
            long startOffset = addresses[doc];
            bytes.length = (int)((addresses[doc + 1L] - startOffset));
            bytesSlice.ReadBytes(startOffset, bytes.bytes, 0, bytes.length);
            return bytes;
        }

        public override void BinaryValues(int size, int[] docs, int docsOffset, BytesRef[] values, int valuesOffset)
        {
            if (size == 0)
            {
                return;
            }

            if (IsContiguous(size, docs, docsOffset))
            {
                long firstStart = addresses[docs[docsOffset]];
                long lastEnd = addresses[docs[docsOffset + size - 1] + 1L];
                int totalBytes = (int)(lastEnd - firstStart);
                byte[] bulk = new byte[totalBytes];
                bytesSlice.ReadBytes(firstStart, bulk, 0, totalBytes);
                for (int di = docsOffset, vi = valuesOffset, end = docsOffset + size; di < end; di++, vi++)
                {
                    int offset = (int)(addresses[docs[di]] - firstStart);
                    int len = (int)(addresses[docs[di] + 1L] - addresses[docs[di]]);
                    values[vi] = new BytesRef(bulk, offset, len);
                }
            }
            else
            {
                for (int di = docsOffset, vi = valuesOffset, end = docsOffset + size; di < end; di++, vi++)
                {
                    int d = docs[di];
                    long startOffset = addresses[d];
                    int len = (int)(addresses[d + 1L] - startOffset);
                    byte[] b = new byte[len];
                    bytesSlice.ReadBytes(startOffset, b, 0, len);
                    values[vi] = new BytesRef(b, 0, len);
                }
            }

            doc = docs[docsOffset + size - 1];
        }

        private readonly int maxDoc;
        private readonly BinaryEntry entry;
        private readonly Lucene.Util.LongValues addresses;
        private readonly RandomAccessInput bytesSlice;
        public AnonymousDenseBinaryDocValues1(int maxDoc, BinaryEntry entry, Lucene.Util.LongValues addresses, RandomAccessInput bytesSlice) : base(maxDoc)
        {
            bytes = new BytesRef(new byte[entry.maxLength], 0, entry.maxLength);
            this.maxDoc = maxDoc;
            this.entry = entry;
            this.addresses = addresses;
            this.bytesSlice = bytesSlice;
        }
    }

    private sealed class AnonymousSparseBinaryDocValues : SparseBinaryDocValues
    {
        internal readonly BytesRef bytes;
        public override BytesRef BinaryValue()
        {
            bytesSlice.ReadBytes((long)(disi.Index()) * length, bytes.bytes, 0, length);
            return bytes;
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly // fixed length
        int length;
        private readonly RandomAccessInput bytesSlice;
        public AnonymousSparseBinaryDocValues(Lucene.Codecs.Lucene90.IndexedDISI disi, // fixed length
        int length, RandomAccessInput bytesSlice) : base(disi)
        {
            this.disi = disi;
            this.length = length;
            this.bytesSlice = bytesSlice;
            bytes = new BytesRef(new byte[length], 0, length);
        }
    }

    private sealed class AnonymousSparseBinaryDocValues1 : SparseBinaryDocValues
    {
        internal readonly BytesRef bytes;
        public override BytesRef BinaryValue()
        {
            int index = disi.Index();
            long startOffset = addresses[index];
            bytes.length = (int)((addresses[index + 1L] - startOffset));
            bytesSlice.ReadBytes(startOffset, bytes.bytes, 0, bytes.length);
            return bytes;
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly BinaryEntry entry;
        private readonly Lucene.Util.LongValues addresses;
        private readonly RandomAccessInput bytesSlice;
        public AnonymousSparseBinaryDocValues1(Lucene.Codecs.Lucene90.IndexedDISI disi, BinaryEntry entry, Lucene.Util.LongValues addresses, RandomAccessInput bytesSlice) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
            this.addresses = addresses;
            this.bytesSlice = bytesSlice;
            bytes = new BytesRef(new byte[entry.maxLength], 0, entry.maxLength);
        }
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        SortedEntry entry = sorted[field.number];
        return GetSorted(entry);
    }

    private SortedDocValues GetSorted(SortedEntry entry)
    {
        // Specialize the common case for ordinals: single block of packed integers.
        NumericEntry ordsEntry = entry.ordsEntry;
        if (ordsEntry.blockShift < 0 && ordsEntry.bitsPerValue > 0)
        {
            if (ordsEntry.gcd != 1 || ordsEntry.minValue != 0 || ordsEntry.table != null)
            {
                throw new InvalidOperationException("Ordinals shouldn't use GCD, offset or table compression");
            }

            RandomAccessInput slice = data.RandomAccessSlice(ordsEntry.valuesOffset, ordsEntry.valuesLength);
            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (slice.Length() > 0)
            {
                slice.Prefetch(0, 1);
            }

            Lucene.Util.LongValues values = GetDirectReaderInstance(slice, ordsEntry.bitsPerValue, 0L, ordsEntry.numValues);
            if (ordsEntry.docsWithFieldOffset == -1)
            {
                // dense
                return new AnonymousBaseSortedDocValues(this, entry, values);
            }
            else if (ordsEntry.docsWithFieldOffset >= 0)
            {
                // sparse but non-empty
                IndexedDISI disi = NewIndexedDISI(ordsEntry.docsWithFieldOffset, ordsEntry.docsWithFieldLength, ordsEntry.jumpTableEntryCount, ordsEntry.denseRankPower, ordsEntry.numValues);
                return new AnonymousBaseSortedDocValues1(entry, values, disi, this);
            }
        }

        NumericDocValues ords = GetNumeric(entry.ordsEntry);
        return new AnonymousBaseSortedDocValues2(entry, ords, this);
    }

    private sealed class AnonymousBaseSortedDocValues : BaseSortedDocValues
    {
        private readonly int maxDoc;
        private int doc = -1;
        public override int OrdValue()
        {
            return (int)(values[doc]);
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        public override int DocIDRunEnd()
        {
            return maxDoc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }

        public override void OrdinalRangeIntoBitSet(int fromDoc, int toDoc, long minOrd, long maxOrd, FixedBitSet bitSet, int offset)
        {
            // Dense packed ordinals: bulk evaluate via the same SIMD path as NumericDocValues
            Lucene90DocValuesProducer.RangeIntoBitSet(values, fromDoc, toDoc, minOrd, maxOrd, bitSet, offset);
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly Util.LongValues values;
        public AnonymousBaseSortedDocValues(Lucene90DocValuesProducer pclass, Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, Util.LongValues values) : base(entry, pclass)
        {
            maxDoc = pclass.maxDoc;
            this.entry = entry;
            this.values = values;
        }
    }

    private sealed class AnonymousBaseSortedDocValues1 : BaseSortedDocValues
    {
        public override int OrdValue()
        {
            return (int)(values[disi.Index()]);
        }

        public override bool AdvanceExact(int target)
        {
            return disi.AdvanceExact(target);
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            disi.IntoBitSet(upTo, bitSet, offset);
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        public override int DocIDRunEnd()
        {
            return disi.DocIDRunEnd();
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly Lucene.Util.LongValues values;
        private readonly // sparse but non-empty
        IndexedDISI disi;
        public AnonymousBaseSortedDocValues1(Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, Lucene.Util.LongValues values, // sparse but non-empty
        IndexedDISI disi, Lucene90DocValuesProducer pclass) : base(entry, pclass)
        {
            this.entry = entry;
            this.values = values;
            this.disi = disi;
        }
    }

    private sealed class AnonymousBaseSortedDocValues2 : BaseSortedDocValues
    {
        public override int OrdValue()
        {
            return (int)(ords.LongValue());
        }

        public override bool AdvanceExact(int target)
        {
            return ords.AdvanceExact(target);
        }

        public override int DocID()
        {
            return ords.DocID();
        }

        public override int NextDoc()
        {
            return ords.NextDoc();
        }

        public override int Advance(int target)
        {
            return ords.Advance(target);
        }

        public override long Cost()
        {
            return ords.Cost();
        }

        public override int DocIDRunEnd()
        {
            return ords.DocIDRunEnd();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            ords.IntoBitSet(upTo, bitSet, offset);
        }

        public override void OrdinalRangeIntoBitSet(int fromDoc, int toDoc, long minOrd, long maxOrd, FixedBitSet bitSet, int offset)
        {
            // Delegate to the underlying NumericDocValues which already has a (possibly SIMD)
            // rangeIntoBitSet override.
            ords.RangeIntoBitSet(fromDoc, toDoc, minOrd, maxOrd, bitSet, offset);
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly NumericDocValues ords;
        public AnonymousBaseSortedDocValues2(Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, NumericDocValues ords, Lucene90DocValuesProducer pclass) : base(entry, pclass)
        {
            this.entry = entry;
            this.ords = ords;
        }
    }

    private abstract class BaseSortedDocValues : SortedDocValues
    {
        internal readonly SortedEntry entry;
        internal readonly Lucene.Index.TermsEnum termsEnum;
        internal BaseSortedDocValues(SortedEntry entry, Lucene90DocValuesProducer pclass)
        {
            this.pclass = pclass;
            this.entry = entry;
            this.termsEnum = TermsEnum();
        }

        public override int GetValueCount()
        {
            return checked((int)entry.termsDictEntry.termsDictSize);
        }

        public override BytesRef LookupOrd(int ord)
        {
            termsEnum.SeekExact(ord);
            return termsEnum.Term();
        }

        public override int LookupTerm(BytesRef key)
        {
            Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(key);
            switch (status)
            {
                case SeekStatus.FOUND:
                    return checked((int)termsEnum.Ord());
                case SeekStatus.NOT_FOUND:
                case SeekStatus.END:
                default:
                    return checked((int)(-1L - termsEnum.Ord()));
                    break;
            }
        }

        public override Lucene.Index.TermsEnum TermsEnum()
        {
            return new TermsDict(entry.termsDictEntry, this.pclass.data, pclass);
        }

        private readonly Lucene90DocValuesProducer pclass;
    }

    private abstract class BaseSortedSetDocValues : SortedSetDocValues
    {
        internal readonly SortedSetEntry entry;
        internal readonly IndexInput data;
        internal readonly Lucene.Index.TermsEnum termsEnum;
        internal BaseSortedSetDocValues(SortedSetEntry entry, IndexInput data, Lucene90DocValuesProducer pclass)
        {
            this.pclass = pclass;
            this.entry = entry;
            this.data = data;
            this.termsEnum = TermsEnum();
        }

        public override long GetValueCount()
        {
            return entry.termsDictEntry.termsDictSize;
        }

        public override BytesRef LookupOrd(long ord)
        {
            termsEnum.SeekExact(ord);
            return termsEnum.Term();
        }

        public override long LookupTerm(BytesRef key)
        {
            Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(key);
            switch (status)
            {
                case SeekStatus.FOUND:
                    return termsEnum.Ord();
                case SeekStatus.NOT_FOUND:
                case SeekStatus.END:
                default:
                    return -1L - termsEnum.Ord();
                    break;
            }
        }

        public override Lucene.Index.TermsEnum TermsEnum()
        {
            return new TermsDict(entry.termsDictEntry, data, pclass);
        }
        private readonly Lucene90DocValuesProducer pclass;
    }

    private class TermsDict : BaseTermsEnum
    {
        internal static readonly int LZ4_DECOMPRESSOR_PADDING = 7;
        internal readonly TermsDictEntry entry;
        internal readonly Lucene.Util.LongValues blockAddresses;
        internal readonly IndexInput bytes;
        internal readonly long blockMask;
        internal readonly Lucene.Util.LongValues indexAddresses;
        internal readonly RandomAccessInput indexBytes;
        internal readonly BytesRef term;
        internal readonly BytesRef blockBuffer;
        internal readonly ByteArrayDataInput blockInput;
        internal long ord = -1;
        internal long currentCompressedBlockStart = -1;
        internal long currentCompressedBlockEnd = -1;
        internal TermsDict(TermsDictEntry entry, IndexInput data, Lucene90DocValuesProducer pclass)
        {
            this.pclass = pclass;
            this.entry = entry;
            RandomAccessInput addressesSlice = data.RandomAccessSlice(entry.termsAddressesOffset, entry.termsAddressesLength);
            blockAddresses = DirectMonotonicReader.GetInstance(entry.termsAddressesMeta, addressesSlice, this.pclass.merging);
            bytes = data.Slice("terms", entry.termsDataOffset, entry.termsDataLength);
            blockMask = (1L << Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT) - 1;
            RandomAccessInput indexAddressesSlice = data.RandomAccessSlice(entry.termsIndexAddressesOffset, entry.termsIndexAddressesLength);
            indexAddresses = DirectMonotonicReader.GetInstance(entry.termsIndexAddressesMeta, indexAddressesSlice, this.pclass.merging);
            indexBytes = data.RandomAccessSlice(entry.termsIndexOffset, entry.termsIndexLength);
            term = new BytesRef(entry.maxTermLength);
            // add the max term length for the dictionary
            // add 7 padding bytes can help decompression run faster.
            int bufferSize = entry.maxBlockLength + entry.maxTermLength + LZ4_DECOMPRESSOR_PADDING;
            blockBuffer = new BytesRef(new byte[bufferSize], 0, bufferSize);
            blockInput = new ByteArrayDataInput();
        }

        public override BytesRef Next()
        {
            if (++ord >= entry.termsDictSize)
            {
                return null;
            }

            if ((ord & blockMask) == 0L)
            {
                DecompressBlock();
            }
            else
            {
                Lucene.Store.DataInput input = blockInput;
                int token = (int)(uint)(input.ReadByte());
                int prefixLength = token & 0x0F;
                int suffixLength = 1 + (token >>> 4);
                if (prefixLength == 15)
                {
                    prefixLength += input.ReadVInt();
                }

                if (suffixLength == 16)
                {
                    suffixLength += input.ReadVInt();
                }

                term.length = prefixLength + suffixLength;
                input.ReadBytes(term.bytes, prefixLength, suffixLength);
            }

            return term;
        }

        public override void SeekExact(long ord)
        {
            if (ord < 0 || ord >= entry.termsDictSize)
            {
                throw new IndexOutOfRangeException();
            }

            // Signed shift since ord is -1 when the terms enum is not positioned
            long currentBlockIndex = this.ord >> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
            long blockIndex = ord >> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
            if (ord < this.ord || blockIndex != currentBlockIndex)
            {
                // The looked up ord is before the current ord or belongs to a different block, seek again
                long blockAddress = blockAddresses[blockIndex];
                bytes.Seek(blockAddress);
                this.ord = (blockIndex << Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT) - 1;
            }

            // Scan to the looked up ord
            while (this.ord < ord)
            {
                Next();
            }
        }

        private BytesRef GetTermFromIndex(long index)
        {
            if (Asserts.Enabled && !(index >= 0 && index <= (entry.termsDictSize - 1) >>> entry.termsDictIndexShift))
                throw new InvalidOperationException("index>=0&&index<=(entry.termsDictSize-1)>>>entry.termsDictIndexShift");
            long start = indexAddresses[index];
            term.length = (int)((indexAddresses[index + 1] - start));
            indexBytes.ReadBytes(start, term.bytes, 0, term.length);
            return term;
        }

        private long SeekTermsIndex(BytesRef text)
        {
            long lo = 0L;
            long hi = (entry.termsDictSize - 1) >> entry.termsDictIndexShift;
            while (lo <= hi)
            {
                long mid = (lo + hi) >>> 1;
                GetTermFromIndex(mid);
                int cmp = term.CompareTo(text);
                if (cmp <= 0)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            if (Asserts.Enabled && !(hi < 0 || GetTermFromIndex(hi).CompareTo(text) <= 0))
                throw new InvalidOperationException("hi<0||GetTermFromIndex(hi).CompareTo(text)<=0");
            if (Asserts.Enabled && !(hi == ((entry.termsDictSize - 1) >> entry.termsDictIndexShift) || GetTermFromIndex(hi + 1).CompareTo(text) > 0))
                throw new InvalidOperationException("hi==((entry.termsDictSize-1)>>entry.termsDictIndexShift)||GetTermFromIndex(hi+1).CompareTo(text)>0");
            // return -1 iff empty term dict
            if (Asserts.Enabled && !(hi < 0 ^ entry.termsDictSize > 0))
                throw new InvalidOperationException("hi<0^entry.termsDictSize>0");
            return hi;
        }

        private BytesRef GetFirstTermFromBlock(long block)
        {
            if (Asserts.Enabled && !(block >= 0 && block <= (entry.termsDictSize - 1) >>> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT))
                throw new InvalidOperationException("block>=0&&block<=(entry.termsDictSize-1)>>>TERMS_DICT_BLOCK_LZ4_SHIFT");
            long blockAddress = blockAddresses[block];
            bytes.Seek(blockAddress);
            term.length = bytes.ReadVInt();
            bytes.ReadBytes(term.bytes, 0, term.length);
            return term;
        }

        private long SeekBlock(BytesRef text)
        {
            long index = SeekTermsIndex(text);
            if (index == -1L)
            {
                // empty terms dict
                this.ord = 0;
                return -2L;
            }

            long ordLo = index << entry.termsDictIndexShift;
            long ordHi = Math.Min(entry.termsDictSize, ordLo + (1L << entry.termsDictIndexShift)) - 1L;
            long blockLo = ordLo >>> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
            long blockHi = ordHi >>> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
            while (blockLo <= blockHi)
            {
                long blockMid = (blockLo + blockHi) >>> 1;
                GetFirstTermFromBlock(blockMid);
                int cmp = term.CompareTo(text);
                if (cmp <= 0)
                {
                    blockLo = blockMid + 1;
                }
                else
                {
                    blockHi = blockMid - 1;
                }
            }

            if (Asserts.Enabled && !(blockHi < 0 || GetFirstTermFromBlock(blockHi).CompareTo(text) <= 0))
                throw new InvalidOperationException("blockHi<0||GetFirstTermFromBlock(blockHi).CompareTo(text)<=0");
            if (Asserts.Enabled && !(blockHi == ((entry.termsDictSize - 1) >>> Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT) || GetFirstTermFromBlock(blockHi + 1).CompareTo(text) > 0))
                throw new InvalidOperationException("blockHi==((entry.termsDictSize-1)>>>TERMS_DICT_BLOCK_LZ4_SHIFT)||GetFirstTermFromBlock(blockHi+1).CompareTo(text)>0");
            // read the block only if term dict is not empty
            if (Asserts.Enabled && !(entry.termsDictSize > 0))
                throw new InvalidOperationException("entry.termsDictSize>0");
            // reset ord and bytes to the ceiling block even if
            // text is before the first term (blockHi == -1)
            long block = Math.Max(blockHi, 0);
            long blockAddress = blockAddresses[block];
            this.ord = block << Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
            bytes.Seek(blockAddress);
            DecompressBlock();
            return blockHi;
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            long block = SeekBlock(text);
            if (block == -2)
            {
                // empty terms dict
                if (Asserts.Enabled && !(entry.termsDictSize == 0))
                    throw new InvalidOperationException("entry.termsDictSize==0");
                return SeekStatus.END;
            }
            else if (block == -1)
            {
                // before the first term
                return SeekStatus.NOT_FOUND;
            }

            while (true)
            {
                int cmp = term.CompareTo(text);
                if (cmp == 0)
                {
                    return SeekStatus.FOUND;
                }
                else if (cmp > 0)
                {
                    return SeekStatus.NOT_FOUND;
                }

                if (Next() == null)
                {
                    return SeekStatus.END;
                }
            }
        }

        private void DecompressBlock()
        {
            // The first term is kept uncompressed, so no need to decompress block if only
            // look up the first term when doing seek block.
            term.length = bytes.ReadVInt();
            bytes.ReadBytes(term.bytes, 0, term.length);
            long offset = bytes.GetFilePointer();
            if (offset < entry.termsDataLength - 1)
            {
                // Avoid decompress again if we are reading a same block.
                if (currentCompressedBlockStart != offset)
                {
                    blockBuffer.offset = term.length;
                    blockBuffer.length = bytes.ReadVInt();
                    // Decompress the remaining of current block, using the first term as a dictionary
                    Array.Copy(term.bytes, 0, blockBuffer.bytes, 0, blockBuffer.offset);
                    LZ4.Decompress(bytes, blockBuffer.length, blockBuffer.bytes, blockBuffer.offset);
                    currentCompressedBlockStart = offset;
                    currentCompressedBlockEnd = bytes.GetFilePointer();
                }
                else
                {
                    // Skip decompression but need to re-seek to block end.
                    bytes.Seek(currentCompressedBlockEnd);
                }

                // Reset the buffer.
                blockInput.Reset(blockBuffer.bytes, blockBuffer.offset, blockBuffer.length);
            }
        }

        public override BytesRef Term()
        {
            return term;
        }

        public override long Ord()
        {
            return ord;
        }

        public override long TotalTermFreq()
        {
            return -1L;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            throw new NotSupportedException();
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            throw new NotSupportedException();
        }

        private readonly Lucene90DocValuesProducer pclass;
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        SortedNumericEntry entry = sortedNumerics[field.number];
        return GetSortedNumeric(entry, skippers[field.number]);
    }

    private SortedNumericDocValues GetSortedNumeric(SortedNumericEntry entry, DocValuesSkipperEntry skipperEntry)
    {
        if (entry.numValues == entry.numDocsWithField)
        {
            return DocValues.Singleton(GetNumeric(entry));
        }

        RandomAccessInput addressesInput = data.RandomAccessSlice(entry.addressesOffset, entry.addressesLength);
        // Prefetch the first page of data. Following pages are expected to get prefetched through
        // read-ahead.
        if (addressesInput.Length() > 0)
        {
            addressesInput.Prefetch(0, 1);
        }

        Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesInput, merging);
        Lucene.Util.LongValues values = GetNumericValues(entry);
        int denseFixedCardinality = FixedCardinality(entry, skipperEntry);
        bool hasGcdEncoding = entry.bitsPerValue > 0 && entry.blockShift < 0 && entry.table == null && (entry.gcd != 1 || entry.minValue != 0);

        if (entry.docsWithFieldOffset == -1)
        {
            // dense
            return new AnonymousSortedNumericDocValues(this, addresses, values, entry, hasGcdEncoding, denseFixedCardinality);
        }
        else
        {
            // sparse
            IndexedDISI disi = NewIndexedDISI(entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numDocsWithField);
            return new AnonymousSortedNumericDocValues1(this, disi, values, entry, hasGcdEncoding, addresses);
        }
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        internal int doc = -1;
        internal long start, end;
        internal int count;
        internal Lucene.Util.LongValues rawValues;

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return this.pclass.maxDoc;
        }

        public override int Advance(int target)
        {
            if (target >= this.pclass.maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            start = addresses[target];
            end = addresses[target + 1L];
            count = (int)((end - start));
            return doc = target;
        }

        public override bool AdvanceExact(int target)
        {
            start = addresses[target];
            end = addresses[target + 1L];
            count = (int)((end - start));
            doc = target;
            return true;
        }

        public override long NextValue()
        {
            return values[start++];
        }

        public override int DocValueCount()
        {
            return count;
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            int endDoc = Math.Min(toDoc, this.pclass.maxDoc);
            if (fromDoc >= endDoc)
            {
                return;
            }

            if (entry.bitsPerValue == 0)
            {
                if (entry.minValue >= minValue && entry.minValue <= maxValue)
                {
                    bitSet.Set(fromDoc - offset, endDoc - offset);
                }

                return;
            }

            Lucene.Util.LongValues v;
            long lo, hi;
            if (hasGcdEncoding && CanTransformGcdBounds(minValue, maxValue, entry.minValue, entry.bitsPerValue))
            {
                long[] bounds = TransformGcdBounds(minValue, maxValue, entry.gcd, entry.minValue, entry.bitsPerValue);
                if (bounds == null)
                {
                    return;
                }

                if (rawValues == null)
                {
                    RandomAccessInput rawSlice = pclass.data.RandomAccessSlice(entry.valuesOffset, entry.valuesLength);
                    rawValues = this.pclass.GetDirectReaderInstance(rawSlice, entry.bitsPerValue, 0L, entry.numValues);
                }

                v = rawValues;
                lo = bounds[0];
                hi = bounds[1];
            }
            else
            {
                v = values;
                lo = minValue;
                hi = maxValue;
            }

            int cardinality = denseFixedCardinality;
            if (cardinality > 1)
            {
                DOC_VALUES_RANGE_SUPPORT.SortedNumericRangeIntoBitSet(v, fromDoc, endDoc, cardinality, lo, hi, bitSet, offset);
                return;
            }

            long startOffset = addresses.Get(fromDoc);

            for (int currentDoc = fromDoc; currentDoc < endDoc; currentDoc++)
            {
                long endOffset = addresses[currentDoc + 1L];
                if (SortedNumericMatchesRange(v, startOffset, endOffset, lo, hi))
                {
                    bitSet.Set(currentDoc - offset);
                }

                startOffset = endOffset;
            }
        }

        public override int DocIDRunEnd()
        {
            return this.pclass.maxDoc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, this.pclass.maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }

        private readonly Lucene90DocValuesProducer pclass;
        private readonly Lucene.Util.LongValues addresses;
        private readonly Lucene.Util.LongValues values;
        private readonly SortedNumericEntry entry;
        private readonly int denseFixedCardinality;
        private readonly bool hasGcdEncoding;
        public AnonymousSortedNumericDocValues(Lucene90DocValuesProducer pclass, Lucene.Util.LongValues addresses, Lucene.Util.LongValues values, SortedNumericEntry entry, bool hasGcdEncoding, int denseFixedCardinality)
        {
            this.pclass = pclass;
            this.addresses = addresses;
            this.values = values;
            this.entry = entry;
            this.hasGcdEncoding = hasGcdEncoding;
            this.denseFixedCardinality = denseFixedCardinality;
        }
    }

    private sealed class AnonymousSortedNumericDocValues1 : SortedNumericDocValues
    {
        internal bool set;
        internal long start, end;
        internal int count;
        internal Lucene.Util.LongValues rawValues;

        public override int NextDoc()
        {
            set = false;
            return disi.NextDoc();
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        public override int Advance(int target)
        {
            set = false;
            return disi.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            set = false;
            return disi.AdvanceExact(target);
        }

        public override long NextValue()
        {
            Set();
            return values[start++];
        }

        public override int DocValueCount()
        {
            Set();
            return count;
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            set = false;
            int endDoc = Math.Min(toDoc, this.pclass.maxDoc);
            if (fromDoc >= endDoc)
            {
                return;
            }

            int currentDoc = disi.DocID();
            if (currentDoc < fromDoc)
            {
                currentDoc = disi.Advance(fromDoc);
            }

            if (currentDoc >= endDoc)
            {
                return;
            }

            if (entry.bitsPerValue == 0)
            {
                if (entry.minValue >= minValue && entry.minValue <= maxValue)
                {
                    disi.IntoBitSet(endDoc, bitSet, offset);
                }

                set = false;
                return;
            }

            Lucene.Util.LongValues v;
            long lo, hi;
            if (hasGcdEncoding && CanTransformGcdBounds(minValue, maxValue, entry.minValue, entry.bitsPerValue))
            {
                long[] bounds = TransformGcdBounds(minValue, maxValue, entry.gcd, entry.minValue, entry.bitsPerValue);
                if (bounds == null)
                {
                    set = false;
                    return;
                }

                if (rawValues == null)
                {
                    RandomAccessInput rawSlice = pclass.data.RandomAccessSlice(entry.valuesOffset, entry.valuesLength);
                    rawValues = this.pclass.GetDirectReaderInstance(rawSlice, entry.bitsPerValue, 0L, entry.numValues);
                }

                v = rawValues;
                lo = bounds[0];
                hi = bounds[1];
            }
            else
            {
                v = values;
                lo = minValue;
                hi = maxValue;
            }

            for (; currentDoc < endDoc; currentDoc = disi.NextDoc())
            {
                int index = disi.Index();
                long startOffset = addresses[index];
                long endOffset = addresses[index + 1L];
                if (SortedNumericMatchesRange(v, startOffset, endOffset, lo, hi))
                {
                    bitSet.Set(currentDoc - offset);
                }
            }

            set = false;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            set = false;
            disi.IntoBitSet(upTo, bitSet, offset);
        }

        private void Set()
        {
            if (set == false)
            {
                int index = disi.Index();
                start = addresses[index];
                end = addresses[index + 1L];
                count = (int)((end - start));
                set = true;
            }
        }

        public override int DocIDRunEnd()
        {
            return disi.DocIDRunEnd();
        }

        private readonly Lucene90DocValuesProducer pclass;
        private readonly // sparse
        IndexedDISI disi;
        private readonly Lucene.Util.LongValues values;
        private readonly SortedNumericEntry entry;
        private readonly Lucene.Util.LongValues addresses;
        private readonly bool hasGcdEncoding;
        public AnonymousSortedNumericDocValues1(Lucene90DocValuesProducer pclass, IndexedDISI disi, Lucene.Util.LongValues values, SortedNumericEntry entry, bool hasGcdEncoding, Lucene.Util.LongValues addresses)
        {
            this.pclass = pclass;
            this.disi = disi;
            this.values = values;
            this.entry = entry;
            this.hasGcdEncoding = hasGcdEncoding;
            this.addresses = addresses;
        }
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        SortedSetEntry entry = sortedSets[field.number];
        if (entry.singleValueEntry != null)
        {
            return DocValues.Singleton(GetSorted(entry.singleValueEntry));
        }

        // Specialize the common case for ordinals: single block of packed integers.
        SortedNumericEntry ordsEntry = entry.ordsEntry;
        if (ordsEntry.blockShift < 0 && ordsEntry.bitsPerValue > 0)
        {
            if (ordsEntry.gcd != 1 || ordsEntry.minValue != 0 || ordsEntry.table != null)
            {
                throw new InvalidOperationException("Ordinals shouldn't use GCD, offset or table compression");
            }

            RandomAccessInput addressesInput = data.RandomAccessSlice(ordsEntry.addressesOffset, ordsEntry.addressesLength);
            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (addressesInput.Length() > 0)
            {
                addressesInput.Prefetch(0, 1);
            }

            Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(ordsEntry.addressesMeta, addressesInput);
            RandomAccessInput slice = data.RandomAccessSlice(ordsEntry.valuesOffset, ordsEntry.valuesLength);
            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (slice.Length() > 0)
            {
                slice.Prefetch(0, 1);
            }

            Lucene.Util.LongValues values = DirectReader.GetInstance(slice, ordsEntry.bitsPerValue);
            if (ordsEntry.docsWithFieldOffset == -1)
            {
                // dense
                return new AnonymousBaseSortedSetDocValues(this, entry, data, values, addresses);
            }
            else if (ordsEntry.docsWithFieldOffset >= 0)
            {
                // sparse but non-empty
                IndexedDISI disi = NewIndexedDISI(ordsEntry.docsWithFieldOffset, ordsEntry.docsWithFieldLength, ordsEntry.jumpTableEntryCount, ordsEntry.denseRankPower, ordsEntry.numValues);
                return new AnonymousBaseSortedSetDocValues1(entry, data, values, disi, addresses, this);
            }
        }

        SortedNumericDocValues ords = GetSortedNumeric(ordsEntry, null);
        return new AnonymousBaseSortedSetDocValues2(entry, data, ords, this);
    }

    private sealed class AnonymousBaseSortedSetDocValues : BaseSortedSetDocValues
    {
        private readonly int maxDoc;
        private int doc = -1;
        private long curr;
        private int count;
        public override long NextOrd()
        {
            return values[curr++];
        }

        public override bool AdvanceExact(int target)
        {
            curr = addresses[target];
            long end = addresses[target + 1L];
            count = (int)((end - curr));
            doc = target;
            return true;
        }

        public override int DocValueCount()
        {
            return count;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            curr = addresses[target];
            long end = addresses[target + 1L];
            count = (int)((end - curr));
            return doc = target;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        public override int DocIDRunEnd()
        {
            return maxDoc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Lucene.Store.IndexInput data;
        private readonly Util.LongValues values;
        private readonly Util.LongValues addresses;
        public AnonymousBaseSortedSetDocValues(Lucene90DocValuesProducer pclass, Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Lucene.Store.IndexInput data, Util.LongValues values, Util.LongValues addresses) : base(entry, data, pclass)
        {
            maxDoc = pclass.maxDoc;
            this.entry = entry;
            this.data = data;
            this.values = values;
            this.addresses = addresses;
        }
    }

    private sealed class AnonymousBaseSortedSetDocValues1 : BaseSortedSetDocValues
    {
        internal bool set;
        internal long curr;
        internal int count;
        public override long NextOrd()
        {
            Set();
            return values[curr++];
        }

        public override bool AdvanceExact(int target)
        {
            set = false;
            return disi.AdvanceExact(target);
        }

        public override int DocValueCount()
        {
            Set();
            return count;
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override int NextDoc()
        {
            set = false;
            return disi.NextDoc();
        }

        public override int Advance(int target)
        {
            set = false;
            return disi.Advance(target);
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            set = false;
            disi.IntoBitSet(upTo, bitSet, offset);
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        private void Set()
        {
            if (set == false)
            {
                int index = disi.Index();
                curr = addresses[index];
                long end = addresses[index + 1L];
                count = (int)((end - curr));
                set = true;
            }
        }

        public override int DocIDRunEnd()
        {
            return disi.DocIDRunEnd();
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Lucene.Store.IndexInput data;
        private readonly Lucene.Util.LongValues values;
        private readonly // sparse but non-empty
        IndexedDISI disi;
        private readonly Lucene.Util.LongValues addresses;
        public AnonymousBaseSortedSetDocValues1(Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Lucene.Store.IndexInput data, Lucene.Util.LongValues values, // sparse but non-empty
        IndexedDISI disi, Lucene.Util.LongValues addresses, Lucene90DocValuesProducer pclass) : base(entry, data, pclass)
        {
            this.entry = entry;
            this.data = data;
            this.values = values;
            this.disi = disi;
            this.addresses = addresses;
        }
    }

    private sealed class AnonymousBaseSortedSetDocValues2 : BaseSortedSetDocValues
    {
        public override long NextOrd()
        {
            return ords.NextValue();
        }

        public override int DocValueCount()
        {
            return ords.DocValueCount();
        }

        public override bool AdvanceExact(int target)
        {
            return ords.AdvanceExact(target);
        }

        public override int DocID()
        {
            return ords.DocID();
        }

        public override int NextDoc()
        {
            return ords.NextDoc();
        }

        public override int Advance(int target)
        {
            return ords.Advance(target);
        }

        public override long Cost()
        {
            return ords.Cost();
        }

        public override int DocIDRunEnd()
        {
            return ords.DocIDRunEnd();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            ords.IntoBitSet(upTo, bitSet, offset);
        }

        private readonly Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Lucene.Store.IndexInput data;
        private readonly SortedNumericDocValues ords;
        public AnonymousBaseSortedSetDocValues2(Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Lucene.Store.IndexInput data, SortedNumericDocValues ords, Lucene90DocValuesProducer pclass) : base(entry, data, pclass)
        {
            this.entry = entry;
            this.data = data;
            this.ords = ords;
        }
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        CodecUtil.ChecksumEntireFile(data, merge);
        if (skipIndexData != null)
        {
            CodecUtil.ChecksumEntireFile(skipIndexData, merge);
        }

        if (disiData != null)
        {
            CodecUtil.ChecksumEntireFile(disiData, merge);
        }
    }

    /// <summary>
    /// Reader for longs split into blocks of different bits per values. The longs are requested by
    /// index and must be accessed in monotonically increasing order.
    /// </summary>
     // Note: The order requirement could be removed as the jump-tables allow for backwards iteration
    // Note 2: The rankSlice is only used if an advance of > 1 block is called. Its construction could
    // be lazy
    private class VaryingBPVReader
    {
        // 2 slices to avoid cache thrashing when using rank
        internal readonly RandomAccessInput slice;
        internal readonly RandomAccessInput rankSlice;
        internal readonly NumericEntry entry;
        internal readonly int shift;
        internal readonly long mul;
        internal readonly int mask;
        internal long block = -1;
        internal long delta;
        internal long offset;
        internal long blockEndOffset;
        internal Lucene.Util.LongValues values;
        internal VaryingBPVReader(Lucene90DocValuesProducer pclass, NumericEntry entry, RandomAccessInput slice)
        {
            this.pclass = pclass;
            this.entry = entry;
            this.slice = slice;
            this.rankSlice = entry.valueJumpTableOffset == -1 ? null : this.pclass.data.RandomAccessSlice(entry.valueJumpTableOffset, this.pclass.data.Length() - entry.valueJumpTableOffset);
            if (rankSlice != null && rankSlice.Length() > 0)
            {
                // Prefetch the first page of data. Following pages are expected to get prefetched through
                // read-ahead.
                rankSlice.Prefetch(0, 1);
            }

            shift = entry.blockShift;
            mul = entry.gcd;
            mask = (1 << shift) - 1;
        }

        internal virtual long GetLongValue(long index)
        {
            long block = index >>> shift;
            if (this.block != block)
            {
                int bitsPerValue;
                do
                {
                    // If the needed block is the one directly following the current block, it is cheaper to
                    // avoid the cache
                    if (rankSlice != null && block != this.block + 1)
                    {
                        blockEndOffset = rankSlice.ReadLong(block * sizeof(long)) - entry.valuesOffset;
                        this.block = block - 1;
                    }

                    offset = blockEndOffset;
                    bitsPerValue = slice.ReadByte(offset++);
                    delta = slice.ReadLong(offset);
                    offset += sizeof(long);
                    if (bitsPerValue == 0)
                    {
                        blockEndOffset = offset;
                    }
                    else
                    {
                        int length = slice.ReadInt(offset);
                        offset += sizeof(int);
                        blockEndOffset = offset + length;
                    }

                    this.block++;
                }
                while (this.block != block);
                int numValues = checked((int)Math.Min(1L << shift, entry.numValues - (block << shift)));
                values = bitsPerValue == 0 ? Util.LongValues.ZEROES : this.pclass.GetDirectReaderInstance(slice, bitsPerValue, offset, numValues);
            }

            return mul * values[index & mask] + delta;
        }

        private readonly Lucene90DocValuesProducer pclass;
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        return GetSkipper(skippers[field.number]);
    }

    private DocValuesSkipper GetSkipper(DocValuesSkipperEntry entry)
    {
        IndexInput skipperSource = skipIndexData != null ? skipIndexData : data;
        // TODO: should we write to disk the actual max level for this segment?
        return new AnonymousDocValuesSkipper(skipperSource, entry);
    }

    private sealed class AnonymousDocValuesSkipper : DocValuesSkipper
    {
        internal IndexInput input;

        internal readonly int[] minDocID = new int[Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL];
        internal readonly int[] maxDocID = new int[Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL];
        AnonymousDocValuesSkipper()
        {
            for (int i = 0; i < Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL; i++)
            {
                minDocID[i] = maxDocID[i] = -1;
            }
        }

        internal readonly long[] minValue = new long[Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL];
        internal readonly long[] maxValue = new long[Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL];
        internal readonly int[] docCount = new int[Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL];
        internal int levels = 1;
        public override void Advance(int target)
        {
            if (input == null)
            {
                input = skipperSource.Slice("doc value skipper", entry.offset, entry.length);
            }

            if (target > entry.maxDocId)
            {
                // skipper is exhausted
                for (int i = 0; i < Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL; i++)
                {
                    minDocID[i] = maxDocID[i] = DocIdSetIterator.NO_MORE_DOCS;
                }
            }
            else
            {
                // find next interval
                if (Asserts.Enabled && !(target > maxDocID[0]))
                    throw new InvalidOperationException("target " + target + " must be bigger that current interval " + maxDocID[0]);
                while (true)
                {
                    levels = input.ReadByte();
                    if (Asserts.Enabled && !(levels <= Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL && levels > 0))
                        throw new InvalidOperationException("level out of range [" + levels + "]");
                    bool valid = true;
                    // check if current interval is competitive or we can jump to the next position
                    for (int level = levels - 1; level >= 0; level--)
                    {
                        if ((maxDocID[level] = input.ReadInt()) < target)
                        {
                            // the jump for the level
                            input.SkipBytes(Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level]);
                            valid = false;
                            break;
                        }

                        minDocID[level] = input.ReadInt();
                        maxValue[level] = input.ReadLong();
                        minValue[level] = input.ReadLong();
                        docCount[level] = input.ReadInt();
                    }

                    if (valid)
                    {
                        // adjust levels
                        while (levels < Lucene.Codecs.Lucene90.Lucene90DocValuesFormat.SKIP_INDEX_MAX_LEVEL && maxDocID[levels] >= target)
                        {
                            levels++;
                        }

                        break;
                    }
                }
            }
        }

        public override int NumLevels()
        {
            return levels;
        }

        public override int MinDocID(int level)
        {
            return minDocID[level];
        }

        public override int MaxDocID(int level)
        {
            return maxDocID[level];
        }

        public override long MinValue(int level)
        {
            return minValue[level];
        }

        public override long MaxValue(int level)
        {
            return maxValue[level];
        }

        public override int DocCount(int level)
        {
            return docCount[level];
        }

        public override long MinValue()
        {
            return entry.minValue;
        }

        public override long MaxValue()
        {
            return entry.maxValue;
        }

        public override int DocCount()
        {
            return entry.docCount;
        }

        public override int MaxValueCount()
        {
            return entry.maxValueCount;
        }

        private readonly DocValuesSkipperEntry entry;
        private readonly IndexInput skipperSource;
        public AnonymousDocValuesSkipper(IndexInput skipperSource, DocValuesSkipperEntry entry):this()
        {
            this.skipperSource = skipperSource;
            this.entry = entry;
        }
    }
}