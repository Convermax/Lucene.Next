using static Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Compress;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
internal sealed class Lucene90DocValuesProducer : DocValuesProducer
{
    private readonly Dictionary<string, NumericEntry> numerics;
    private readonly Dictionary<string, BinaryEntry> binaries;
    private readonly Dictionary<string, SortedEntry> sorted;
    private readonly Dictionary<string, SortedSetEntry> sortedSets;
    private readonly Dictionary<string, SortedNumericEntry> sortedNumerics;
    private readonly Dictionary<string, DocValuesSkipperEntry> skippers;
    private readonly IndexInput data;
    private readonly int maxDoc;
    private int version = -1;
    private readonly bool merging;
    /// <summary>
    /// expert: instantiates a new reader
    /// </summary>
    internal Lucene90DocValuesProducer(SegmentReadState state, string dataCodec, string dataExtension, string metaCodec, string metaExtension)
    {
        string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, metaExtension);
        this.maxDoc = state.segmentInfo.MaxDoc();
        numerics = new Dictionary();
        binaries = new Dictionary();
        sorted = new Dictionary();
        sortedSets = new Dictionary();
        sortedNumerics = new Dictionary();
        skippers = new Dictionary();
        merging = false;
        // read in the entries from the metadata file.
        using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = state.directory.OpenChecksumInput(metaName))
        {
            Exception priorE = null;
            try
            {
                version = CodecUtil.CheckIndexHeader(@in, metaCodec, Lucene90DocValuesFormat.VERSION_START, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                ReadFields(@in, state.fieldInfos);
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
        // Doc-values have a forward-only access pattern, so pass ReadAdvice.NORMAL to perform
        // readahead.
        this.data = state.directory.OpenInput(dataName, state.context.WithReadAdvice(ReadAdvice.NORMAL));
        bool success = false;
        try
        {
            int version2 = CodecUtil.CheckIndexHeader(data, dataCodec, Lucene90DocValuesFormat.VERSION_START, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (version != version2)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + version + ", data=" + version2, data);
            }

            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(data);
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(this.data);
            }
        }
    }

    // Used for cloning
    private Lucene90DocValuesProducer(Dictionary<string, NumericEntry> numerics, Dictionary<string, BinaryEntry> binaries, Dictionary<string, SortedEntry> sorted, Dictionary<string, SortedSetEntry> sortedSets, Dictionary<string, SortedNumericEntry> sortedNumerics, Dictionary<string, DocValuesSkipperEntry> skippers, IndexInput data, int maxDoc, int version, bool merging)
    {
        this.numerics = numerics;
        this.binaries = binaries;
        this.sorted = sorted;
        this.sortedSets = sortedSets;
        this.sortedNumerics = sortedNumerics;
        this.skippers = skippers;
        this.data = data.Clone();
        this.maxDoc = maxDoc;
        this.version = version;
        this.merging = merging;
    }

    public override DocValuesProducer GetMergeInstance()
    {
        return new Lucene90DocValuesProducer(numerics, binaries, sorted, sortedSets, sortedNumerics, skippers, data, maxDoc, version, true);
    }

    private void ReadFields(IndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            byte type = meta.ReadByte();
            if (info.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
            {
                skippers.Put(info.name, ReadDocValueSkipperMeta(meta));
            }

            if (type == Lucene90DocValuesFormat.NUMERIC)
            {
                numerics.Put(info.name, ReadNumeric(meta));
            }
            else if (type == Lucene90DocValuesFormat.BINARY)
            {
                binaries.Put(info.name, ReadBinary(meta));
            }
            else if (type == Lucene90DocValuesFormat.SORTED)
            {
                sorted.Put(info.name, ReadSorted(meta));
            }
            else if (type == Lucene90DocValuesFormat.SORTED_SET)
            {
                sortedSets.Put(info.name, ReadSortedSet(meta));
            }
            else if (type == Lucene90DocValuesFormat.SORTED_NUMERIC)
            {
                sortedNumerics.Put(info.name, ReadSortedNumeric(meta));
            }
            else
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid type: " + type, meta);
            }
        }
    }

    private NumericEntry ReadNumeric(IndexInput meta)
    {
        NumericEntry entry = new NumericEntry();
        ReadNumeric(meta, entry);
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
        return new DocValuesSkipperEntry(offset, length, minValue, maxValue, docCount, maxDocID);
    }

    private void ReadNumeric(IndexInput meta, NumericEntry entry)
    {
        entry.docsWithFieldOffset = meta.ReadLong();
        entry.docsWithFieldLength = meta.ReadLong();
        entry.jumpTableEntryCount = meta.ReadShort();
        entry.denseRankPower = meta.ReadByte();
        entry.numValues = meta.ReadLong();
        int tableSize = meta.ReadInt();
        if (tableSize > 256)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid table size: " + tableSize, meta);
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

    private SortedEntry ReadSorted(IndexInput meta)
    {
        SortedEntry entry = new SortedEntry();
        entry.ordsEntry = new NumericEntry();
        ReadNumeric(meta, entry.ordsEntry);
        entry.termsDictEntry = new TermsDictEntry();
        ReadTermDict(meta, entry.termsDictEntry);
        return entry;
    }

    private SortedSetEntry ReadSortedSet(IndexInput meta)
    {
        SortedSetEntry entry = new SortedSetEntry();
        byte multiValued = meta.ReadByte();
        switch (multiValued)
        {
            case 0:
                entry.singleValueEntry = ReadSorted(meta);
                return entry;
            case 1:
                break;
            default:
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid multiValued flag: " + multiValued, meta);
                break;
        }

        entry.ordsEntry = new SortedNumericEntry();
        ReadSortedNumeric(meta, entry.ordsEntry);
        entry.termsDictEntry = new TermsDictEntry();
        ReadTermDict(meta, entry.termsDictEntry);
        return entry;
    }

    private static void ReadTermDict(IndexInput meta, TermsDictEntry entry)
    {
        entry.termsDictSize = meta.ReadVLong();
        int blockShift = meta.ReadInt();
        long addressesSize = (entry.termsDictSize + (1L << TERMS_DICT_BLOCK_LZ4_SHIFT) - 1) >>> TERMS_DICT_BLOCK_LZ4_SHIFT;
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

    private SortedNumericEntry ReadSortedNumeric(IndexInput meta)
    {
        SortedNumericEntry entry = new SortedNumericEntry();
        ReadSortedNumeric(meta, entry);
        return entry;
    }

    private SortedNumericEntry ReadSortedNumeric(IndexInput meta, SortedNumericEntry entry)
    {
        ReadNumeric(meta, entry);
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
        data.Dispose();
    }

    private record DocValuesSkipperEntry(long offset, long length, long minValue, long maxValue, int docCount, int maxDocId)
    {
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
        NumericEntry entry = numerics[field.name];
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

        public override long Cost()
        {
            return disi.Cost();
        }
    }

    private Org.Apache.Lucene.Util.LongValues GetDirectReaderInstance(RandomAccessInput slice, int bitsPerValue, long offset, long numValues)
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

    private NumericDocValues GetNumeric(NumericEntry entry)
    {
        if (entry.docsWithFieldOffset == -2)
        {
            // empty
            return DocValues.EmptyNumeric();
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
                    return new AnonymousDenseNumericDocValues1(maxDoc, entry, slice);
                }
                else
                {
                    Org.Apache.Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
                    if (entry.table != null)
                    {
                        long[] table = entry.table;
                        return new AnonymousDenseNumericDocValues2(maxDoc, table, values);
                    }
                    else if (entry.gcd == 1 && entry.minValue == 0)
                    {
                        // Common case for ordinals, which are encoded as numerics
                        return new AnonymousDenseNumericDocValues3(maxDoc, values);
                    }
                    else
                    {
                        long mul = entry.gcd;
                        long delta = entry.minValue;
                        return new AnonymousDenseNumericDocValues4(maxDoc, mul, values, delta);
                    }
                }
            }
        }
        else
        {
            // sparse
            IndexedDISI disi = new IndexedDISI(data, entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numValues);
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
                    return new AnonymousSparseNumericDocValues1(disi, entry, slice);
                }
                else
                {
                    Org.Apache.Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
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
        internal readonly VaryingBPVReader vBPVReader = new VaryingBPVReader(entry, slice);
        public override long LongValue()
        {
            return vBPVReader.GetLongValue(doc);
        }

        private readonly int maxDoc;
        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNumericDocValues1(int maxDoc, NumericEntry entry, RandomAccessInput slice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.entry = entry;
            this.slice = slice;
        }
    }

    private sealed class AnonymousDenseNumericDocValues2 : DenseNumericDocValues
    {
        public override long LongValue()
        {
            return table[(int)(values[doc])];
        }

        private readonly int maxDoc;
        private readonly long[] table;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousDenseNumericDocValues2(int maxDoc, long[] table, Org.Apache.Lucene.Util.LongValues values) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.table = table;
            this.values = values;
        }
    }

    private sealed class AnonymousDenseNumericDocValues3 : DenseNumericDocValues
    {
        public override long LongValue()
        {
            return values[doc];
        }

        private readonly int maxDoc;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousDenseNumericDocValues3(int maxDoc, Org.Apache.Lucene.Util.LongValues values) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.values = values;
        }
    }

    private sealed class AnonymousDenseNumericDocValues4 : DenseNumericDocValues
    {
        public override long LongValue()
        {
            return mul * values[doc] + delta;
        }

        private readonly int maxDoc;
        private readonly long mul;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly long delta;
        public AnonymousDenseNumericDocValues4(int maxDoc, long mul, Org.Apache.Lucene.Util.LongValues values, long delta) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.mul = mul;
            this.values = values;
            this.delta = delta;
        }
    }

    private sealed class AnonymousSparseNumericDocValues : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return entry.minValue;
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly NumericEntry entry;
        public AnonymousSparseNumericDocValues(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, NumericEntry entry) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
        }
    }

    private sealed class AnonymousSparseNumericDocValues1 : SparseNumericDocValues
    {
        internal readonly VaryingBPVReader vBPVReader = new VaryingBPVReader(entry, slice);
        public override long LongValue()
        {
            int index = disi.Index();
            return vBPVReader.GetLongValue(index);
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNumericDocValues1(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, NumericEntry entry, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
            this.slice = slice;
        }
    }

    private sealed class AnonymousSparseNumericDocValues2 : SparseNumericDocValues
    {
        public override long LongValue()
        {
            return table[(int)(values[disi.Index()])];
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly long[] table;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousSparseNumericDocValues2(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, long[] table, Org.Apache.Lucene.Util.LongValues values) : base(disi)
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousSparseNumericDocValues3(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, Org.Apache.Lucene.Util.LongValues values) : base(disi)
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly long mul;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly long delta;
        public AnonymousSparseNumericDocValues4(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, long mul, Org.Apache.Lucene.Util.LongValues values, long delta) : base(disi)
        {
            this.disi = disi;
            this.mul = mul;
            this.values = values;
            this.delta = delta;
        }
    }

    private Org.Apache.Lucene.Util.LongValues GetNumericValues(NumericEntry entry)
    {
        if (entry.bitsPerValue == 0)
        {
            return new AnonymousOrgApacheLuceneUtilLongValues(entry);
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
                return new AnonymousOrgApacheLuceneUtilLongValues1(entry, slice);
            }
            else
            {
                Org.Apache.Lucene.Util.LongValues values = GetDirectReaderInstance(slice, entry.bitsPerValue, 0L, entry.numValues);
                if (entry.table != null)
                {
                    long[] table = entry.table;
                    return new AnonymousOrgApacheLuceneUtilLongValues2(table, values);
                }
                else if (entry.gcd != 1)
                {
                    long gcd = entry.gcd;
                    long minValue = entry.minValue;
                    return new AnonymousOrgApacheLuceneUtilLongValues3(values, gcd, minValue);
                }
                else if (entry.minValue != 0)
                {
                    long minValue = entry.minValue;
                    return new AnonymousOrgApacheLuceneUtilLongValues4(values, minValue);
                }
                else
                {
                    return values;
                }
            }
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return entry.minValue;
        }

        private readonly NumericEntry entry;
        public AnonymousOrgApacheLuceneUtilLongValues(NumericEntry entry)
        {
            this.entry = entry;
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues1 : Org.Apache.Lucene.Util.LongValues
    {
        internal readonly VaryingBPVReader vBPVReader = new VaryingBPVReader(entry, slice);
        public override long Get(long index)
        {
            try
            {
                return vBPVReader.GetLongValue(index);
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
        }

        private readonly NumericEntry entry;
        private readonly RandomAccessInput slice;
        public AnonymousOrgApacheLuceneUtilLongValues1(NumericEntry entry, RandomAccessInput slice)
        {
            this.entry = entry;
            this.slice = slice;
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues2 : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return table[(int)(values[index])];
        }

        private readonly long[] table;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousOrgApacheLuceneUtilLongValues2(long[] table, Org.Apache.Lucene.Util.LongValues values)
        {
            this.table = table;
            this.values = values;
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues3 : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return values[index] * gcd + minValue;
        }

        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly long gcd;
        private readonly long minValue;
        public AnonymousOrgApacheLuceneUtilLongValues3(Org.Apache.Lucene.Util.LongValues values, long gcd, long minValue)
        {
            this.values = values;
            this.gcd = gcd;
            this.minValue = minValue;
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues4 : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return values[index] + minValue;
        }

        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly long minValue;
        public AnonymousOrgApacheLuceneUtilLongValues4(Org.Apache.Lucene.Util.LongValues values, long minValue)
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
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        BinaryEntry entry = binaries[field.name];
        if (entry.docsWithFieldOffset == -2)
        {
            return DocValues.EmptyBinary();
        }

        IndexInput bytesSlice = data.Slice("fixed-binary", entry.dataOffset, entry.dataLength);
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

                Org.Apache.Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesData, merging);
                return new AnonymousDenseBinaryDocValues1(maxDoc, entry, addresses, bytesSlice);
            }
        }
        else
        {
            // sparse
            IndexedDISI disi = new IndexedDISI(data, entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numDocsWithField);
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

                Org.Apache.Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesData);
                return new AnonymousSparseBinaryDocValues1(disi, entry, addresses, bytesSlice);
            }
        }
    }

    private sealed class AnonymousDenseBinaryDocValues : DenseBinaryDocValues
    {
        internal readonly BytesRef bytes = new BytesRef(new byte[length], 0, length);
        public override BytesRef BinaryValue()
        {
            bytesSlice.Seek((long)(doc) * length);
            bytesSlice.ReadBytes(bytes.bytes, 0, length);
            return bytes;
        }

        private readonly int maxDoc;
        private readonly // fixed length
        int length;
        private readonly IndexInput bytesSlice;
        public AnonymousDenseBinaryDocValues(int maxDoc, // fixed length
        int length, IndexInput bytesSlice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.length = length;
            this.bytesSlice = bytesSlice;
        }
    }

    private sealed class AnonymousDenseBinaryDocValues1 : DenseBinaryDocValues
    {
        internal readonly BytesRef bytes = new BytesRef(new byte[entry.maxLength], 0, entry.maxLength);
        public override BytesRef BinaryValue()
        {
            long startOffset = addresses[doc];
            bytes.length = (int)((addresses[doc + 1L] - startOffset));
            bytesSlice.Seek(startOffset);
            bytesSlice.ReadBytes(bytes.bytes, 0, bytes.length);
            return bytes;
        }

        private readonly int maxDoc;
        private readonly BinaryEntry entry;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        private readonly IndexInput bytesSlice;
        public AnonymousDenseBinaryDocValues1(int maxDoc, BinaryEntry entry, Org.Apache.Lucene.Util.LongValues addresses, IndexInput bytesSlice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.entry = entry;
            this.addresses = addresses;
            this.bytesSlice = bytesSlice;
        }
    }

    private sealed class AnonymousSparseBinaryDocValues : SparseBinaryDocValues
    {
        internal readonly BytesRef bytes = new BytesRef(new byte[length], 0, length);
        public override BytesRef BinaryValue()
        {
            bytesSlice.Seek((long)(disi.Index()) * length);
            bytesSlice.ReadBytes(bytes.bytes, 0, length);
            return bytes;
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly // fixed length
        int length;
        private readonly IndexInput bytesSlice;
        public AnonymousSparseBinaryDocValues(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, // fixed length
        int length, IndexInput bytesSlice) : base(disi)
        {
            this.disi = disi;
            this.length = length;
            this.bytesSlice = bytesSlice;
        }
    }

    private sealed class AnonymousSparseBinaryDocValues1 : SparseBinaryDocValues
    {
        internal readonly BytesRef bytes = new BytesRef(new byte[entry.maxLength], 0, entry.maxLength);
        public override BytesRef BinaryValue()
        {
            int index = disi.Index();
            long startOffset = addresses[index];
            bytes.length = (int)((addresses[index + 1L] - startOffset));
            bytesSlice.Seek(startOffset);
            bytesSlice.ReadBytes(bytes.bytes, 0, bytes.length);
            return bytes;
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly BinaryEntry entry;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        private readonly IndexInput bytesSlice;
        public AnonymousSparseBinaryDocValues1(Org.Apache.Lucene.Codecs.Lucene90.IndexedDISI disi, BinaryEntry entry, Org.Apache.Lucene.Util.LongValues addresses, IndexInput bytesSlice) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
            this.addresses = addresses;
            this.bytesSlice = bytesSlice;
        }
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        SortedEntry entry = sorted[field.name];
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

            Org.Apache.Lucene.Util.LongValues values = GetDirectReaderInstance(slice, ordsEntry.bitsPerValue, 0L, ordsEntry.numValues);
            if (ordsEntry.docsWithFieldOffset == -1)
            {
                // dense
                return new AnonymousBaseSortedDocValues(entry, values);
            }
            else if (ordsEntry.docsWithFieldOffset >= 0)
            {
                // sparse but non-empty
                IndexedDISI disi = new IndexedDISI(data, ordsEntry.docsWithFieldOffset, ordsEntry.docsWithFieldLength, ordsEntry.jumpTableEntryCount, ordsEntry.denseRankPower, ordsEntry.numValues);
                return new AnonymousBaseSortedDocValues1(entry, values, disi);
            }
        }

        NumericDocValues ords = GetNumeric(entry.ordsEntry);
        return new AnonymousBaseSortedDocValues2(entry, ords);
    }

    private sealed class AnonymousBaseSortedDocValues : BaseSortedDocValues
    {
        private readonly int maxDoc = this.maxDoc;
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousBaseSortedDocValues(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, Org.Apache.Lucene.Util.LongValues values) : base(entry)
        {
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

        public override long Cost()
        {
            return disi.Cost();
        }

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly // sparse but non-empty
        IndexedDISI disi;
        public AnonymousBaseSortedDocValues1(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, Org.Apache.Lucene.Util.LongValues values, // sparse but non-empty
        IndexedDISI disi) : base(entry)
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry;
        private readonly NumericDocValues ords;
        public AnonymousBaseSortedDocValues2(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedEntry entry, NumericDocValues ords) : base(entry)
        {
            this.entry = entry;
            this.ords = ords;
        }
    }

    private abstract class BaseSortedDocValues : SortedDocValues
    {
        internal readonly SortedEntry entry;
        internal readonly Org.Apache.Lucene.Index.TermsEnum termsEnum;
        internal BaseSortedDocValues(SortedEntry entry)
        {
            this.entry = entry;
            this.termsEnum = TermsEnum();
        }

        public override int GetValueCount()
        {
            return Math.ToIntExact(entry.termsDictEntry.termsDictSize);
        }

        public override BytesRef LookupOrd(int ord)
        {
            termsEnum.SeekExact(ord);
            return termsEnum.Term();
        }

        public override int LookupTerm(BytesRef key)
        {
            Org.Apache.Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(key);
            switch (status)
            {
                case FOUND:
                    return Math.ToIntExact(termsEnum.Ord());
                case NOT_FOUND:
                case END:
                default:
                    return Math.ToIntExact(-1L - termsEnum.Ord());
                    break;
            }
        }

        public override Org.Apache.Lucene.Index.TermsEnum TermsEnum()
        {
            return new TermsDict(entry.termsDictEntry, this.pclass.data);
        }

        private readonly Lucene90DocValuesProducer pclass;
    }

    private abstract class BaseSortedSetDocValues : SortedSetDocValues
    {
        internal readonly SortedSetEntry entry;
        internal readonly IndexInput data;
        internal readonly Org.Apache.Lucene.Index.TermsEnum termsEnum;
        internal BaseSortedSetDocValues(SortedSetEntry entry, IndexInput data)
        {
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
            Org.Apache.Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(key);
            switch (status)
            {
                case FOUND:
                    return termsEnum.Ord();
                case NOT_FOUND:
                case END:
                default:
                    return -1L - termsEnum.Ord();
                    break;
            }
        }

        public override Org.Apache.Lucene.Index.TermsEnum TermsEnum()
        {
            return new TermsDict(entry.termsDictEntry, data);
        }
    }

    private class TermsDict : BaseTermsEnum
    {
        internal static readonly int LZ4_DECOMPRESSOR_PADDING = 7;
        internal readonly TermsDictEntry entry;
        internal readonly Org.Apache.Lucene.Util.LongValues blockAddresses;
        internal readonly IndexInput bytes;
        internal readonly long blockMask;
        internal readonly Org.Apache.Lucene.Util.LongValues indexAddresses;
        internal readonly IndexInput indexBytes;
        internal readonly BytesRef term;
        internal long ord = -1;
        internal BytesRef blockBuffer = null;
        internal ByteArrayDataInput blockInput = null;
        internal long currentCompressedBlockStart = -1;
        internal long currentCompressedBlockEnd = -1;
        internal TermsDict(TermsDictEntry entry, IndexInput data)
        {
            this.entry = entry;
            RandomAccessInput addressesSlice = data.RandomAccessSlice(entry.termsAddressesOffset, entry.termsAddressesLength);
            blockAddresses = DirectMonotonicReader.GetInstance(entry.termsAddressesMeta, addressesSlice, this.pclass.merging);
            bytes = data.Slice("terms", entry.termsDataOffset, entry.termsDataLength);
            blockMask = (1L << TERMS_DICT_BLOCK_LZ4_SHIFT) - 1;
            RandomAccessInput indexAddressesSlice = data.RandomAccessSlice(entry.termsIndexAddressesOffset, entry.termsIndexAddressesLength);
            indexAddresses = DirectMonotonicReader.GetInstance(entry.termsIndexAddressesMeta, indexAddressesSlice, this.pclass.merging);
            indexBytes = data.Slice("terms-index", entry.termsIndexOffset, entry.termsIndexLength);
            term = new BytesRef(entry.maxTermLength);
            // add the max term length for the dictionary
            // add 7 padding bytes can help decompression run faster.
            int bufferSize = entry.maxBlockLength + entry.maxTermLength + LZ4_DECOMPRESSOR_PADDING;
            blockBuffer = new BytesRef(new byte[bufferSize], 0, bufferSize);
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
                Org.Apache.Lucene.Store.DataInput input = blockInput;
                int token = (uint)(input.ReadByte());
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
                throw new IndexOutOfBoundsException();
            }

            // Signed shift since ord is -1 when the terms enum is not positioned
            long currentBlockIndex = this.ord >> TERMS_DICT_BLOCK_LZ4_SHIFT;
            long blockIndex = ord >> TERMS_DICT_BLOCK_LZ4_SHIFT;
            if (ord < this.ord || blockIndex != currentBlockIndex)
            {
                // The looked up ord is before the current ord or belongs to a different block, seek again
                long blockAddress = blockAddresses[blockIndex];
                bytes.Seek(blockAddress);
                this.ord = (blockIndex << TERMS_DICT_BLOCK_LZ4_SHIFT) - 1;
            }

            // Scan to the looked up ord
            while (this.ord < ord)
            {
                Next();
            }
        }

        private BytesRef GetTermFromIndex(long index)
        {
            if (!(index >= 0 && index <= (entry.termsDictSize - 1) >>> entry.termsDictIndexShift))
                Debug.Fail("index>=0&&index<=(entry.termsDictSize-1)>>>entry.termsDictIndexShift");
            long start = indexAddresses[index];
            term.length = (int)((indexAddresses[index + 1] - start));
            indexBytes.Seek(start);
            indexBytes.ReadBytes(term.bytes, 0, term.length);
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

            if (!(hi < 0 || GetTermFromIndex(hi).CompareTo(text) <= 0))
                Debug.Fail("hi<0||GetTermFromIndex(hi).CompareTo(text)<=0");
            if (!(hi == ((entry.termsDictSize - 1) >> entry.termsDictIndexShift) || GetTermFromIndex(hi + 1).CompareTo(text) > 0))
                Debug.Fail("hi==((entry.termsDictSize-1)>>entry.termsDictIndexShift)||GetTermFromIndex(hi+1).CompareTo(text)>0");
            // return -1 iff empty term dict
            if (!(hi < 0 ^ entry.termsDictSize > 0))
                Debug.Fail("hi<0^entry.termsDictSize>0");
            return hi;
        }

        private BytesRef GetFirstTermFromBlock(long block)
        {
            if (!(block >= 0 && block <= (entry.termsDictSize - 1) >>> TERMS_DICT_BLOCK_LZ4_SHIFT))
                Debug.Fail("block>=0&&block<=(entry.termsDictSize-1)>>>TERMS_DICT_BLOCK_LZ4_SHIFT");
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
            long blockLo = ordLo >>> TERMS_DICT_BLOCK_LZ4_SHIFT;
            long blockHi = ordHi >>> TERMS_DICT_BLOCK_LZ4_SHIFT;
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

            if (!(blockHi < 0 || GetFirstTermFromBlock(blockHi).CompareTo(text) <= 0))
                Debug.Fail("blockHi<0||GetFirstTermFromBlock(blockHi).CompareTo(text)<=0");
            if (!(blockHi == ((entry.termsDictSize - 1) >>> TERMS_DICT_BLOCK_LZ4_SHIFT) || GetFirstTermFromBlock(blockHi + 1).CompareTo(text) > 0))
                Debug.Fail("blockHi==((entry.termsDictSize-1)>>>TERMS_DICT_BLOCK_LZ4_SHIFT)||GetFirstTermFromBlock(blockHi+1).CompareTo(text)>0");
            // read the block only if term dict is not empty
            if (!(entry.termsDictSize > 0))
                Debug.Fail("entry.termsDictSize>0");
            // reset ord and bytes to the ceiling block even if
            // text is before the first term (blockHi == -1)
            long block = Math.Max(blockHi, 0);
            long blockAddress = blockAddresses[block];
            this.ord = block << TERMS_DICT_BLOCK_LZ4_SHIFT;
            bytes.Seek(blockAddress);
            DecompressBlock();
            return blockHi;
        }

        public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            long block = SeekBlock(text);
            if (block == -2)
            {
                // empty terms dict
                if (!(entry.termsDictSize == 0))
                    Debug.Fail("entry.termsDictSize==0");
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
                blockInput = new ByteArrayDataInput(blockBuffer.bytes, blockBuffer.offset, blockBuffer.length);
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
        SortedNumericEntry entry = sortedNumerics[field.name];
        return GetSortedNumeric(entry);
    }

    private SortedNumericDocValues GetSortedNumeric(SortedNumericEntry entry)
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

        Org.Apache.Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(entry.addressesMeta, addressesInput, merging);
        Org.Apache.Lucene.Util.LongValues values = GetNumericValues(entry);
        if (entry.docsWithFieldOffset == -1)
        {
            // dense
            return new AnonymousSortedNumericDocValues(this, addresses, values);
        }
        else
        {
            // sparse
            IndexedDISI disi = new IndexedDISI(data, entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount, entry.denseRankPower, entry.numDocsWithField);
            return new AnonymousSortedNumericDocValues1(disi, values, addresses);
        }
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        internal int doc = -1;
        internal long start, end;
        internal int count;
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

        private readonly Lucene90DocValuesProducer pclass;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        public AnonymousSortedNumericDocValues(Lucene90DocValuesProducer pclass, Org.Apache.Lucene.Util.LongValues addresses, Org.Apache.Lucene.Util.LongValues values)
        {
            this.pclass = pclass;
            this.addresses = addresses;
            this.values = values;
        }
    }

    private sealed class AnonymousSortedNumericDocValues1 : SortedNumericDocValues
    {
        internal bool set;
        internal long start, end;
        internal int count;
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

        private readonly // sparse
        IndexedDISI disi;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        public AnonymousSortedNumericDocValues1(// sparse
        IndexedDISI disi, Org.Apache.Lucene.Util.LongValues values, Org.Apache.Lucene.Util.LongValues addresses)
        {
            this.disi = disi;
            this.values = values;
            this.addresses = addresses;
        }
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        SortedSetEntry entry = sortedSets[field.name];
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

            Org.Apache.Lucene.Util.LongValues addresses = DirectMonotonicReader.GetInstance(ordsEntry.addressesMeta, addressesInput);
            RandomAccessInput slice = data.RandomAccessSlice(ordsEntry.valuesOffset, ordsEntry.valuesLength);
            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (slice.Length() > 0)
            {
                slice.Prefetch(0, 1);
            }

            Org.Apache.Lucene.Util.LongValues values = DirectReader.GetInstance(slice, ordsEntry.bitsPerValue);
            if (ordsEntry.docsWithFieldOffset == -1)
            {
                // dense
                return new AnonymousBaseSortedSetDocValues(entry, data, values, addresses);
            }
            else if (ordsEntry.docsWithFieldOffset >= 0)
            {
                // sparse but non-empty
                IndexedDISI disi = new IndexedDISI(data, ordsEntry.docsWithFieldOffset, ordsEntry.docsWithFieldLength, ordsEntry.jumpTableEntryCount, ordsEntry.denseRankPower, ordsEntry.numValues);
                return new AnonymousBaseSortedSetDocValues1(entry, data, values, disi, addresses);
            }
        }

        SortedNumericDocValues ords = GetSortedNumeric(ordsEntry);
        return new AnonymousBaseSortedSetDocValues2(entry, data, ords);
    }

    private sealed class AnonymousBaseSortedSetDocValues : BaseSortedSetDocValues
    {
        private readonly int maxDoc = this.maxDoc;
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Org.Apache.Lucene.Store.IndexInput data;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        public AnonymousBaseSortedSetDocValues(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Org.Apache.Lucene.Store.IndexInput data, Org.Apache.Lucene.Util.LongValues values, Org.Apache.Lucene.Util.LongValues addresses) : base(entry, data)
        {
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Org.Apache.Lucene.Store.IndexInput data;
        private readonly Org.Apache.Lucene.Util.LongValues values;
        private readonly // sparse but non-empty
        IndexedDISI disi;
        private readonly Org.Apache.Lucene.Util.LongValues addresses;
        public AnonymousBaseSortedSetDocValues1(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Org.Apache.Lucene.Store.IndexInput data, Org.Apache.Lucene.Util.LongValues values, // sparse but non-empty
        IndexedDISI disi, Org.Apache.Lucene.Util.LongValues addresses) : base(entry, data)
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

        private readonly Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry;
        private readonly Org.Apache.Lucene.Store.IndexInput data;
        private readonly SortedNumericDocValues ords;
        public AnonymousBaseSortedSetDocValues2(Org.Apache.Lucene.Codecs.Lucene90.Lucene90DocValuesProducer.SortedSetEntry entry, Org.Apache.Lucene.Store.IndexInput data, SortedNumericDocValues ords) : base(entry, data)
        {
            this.entry = entry;
            this.data = data;
            this.ords = ords;
        }
    }

    public override void CheckIntegrity()
    {
        CodecUtil.ChecksumEntireFile(data);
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
        internal Org.Apache.Lucene.Util.LongValues values;
        internal VaryingBPVReader(NumericEntry entry, RandomAccessInput slice)
        {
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
                int numValues = Math.ToIntExact(Math.Min(1 << shift, entry.numValues - (block << shift)));
                values = bitsPerValue == 0 ? LongValues.ZEROES : this.pclass.GetDirectReaderInstance(slice, bitsPerValue, offset, numValues);
            }

            return mul * values[index & mask] + delta;
        }

        private readonly Lucene90DocValuesProducer pclass;
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        DocValuesSkipperEntry entry = skippers[field.name];
        IndexInput input = data.Slice("doc value skipper", entry.offset, entry.length);
        // Prefetch the first page of data. Following pages are expected to get prefetched through
        // read-ahead.
        if (input.Length() > 0)
        {
            input.Prefetch(0, 1);
        }

        // TODO: should we write to disk the actual max level for this segment?
        return new AnonymousDocValuesSkipper(entry, input);
    }

    private sealed class AnonymousDocValuesSkipper : DocValuesSkipper
    {
        internal readonly int[] minDocID = new int[SKIP_INDEX_MAX_LEVEL];
        internal readonly int[] maxDocID = new int[SKIP_INDEX_MAX_LEVEL];
        AnonymousDocValuesSkipper()
        {
            for (int i = 0; i < SKIP_INDEX_MAX_LEVEL; i++)
            {
                minDocID[i] = maxDocID[i] = -1;
            }
        }

        internal readonly long[] minValue = new long[SKIP_INDEX_MAX_LEVEL];
        internal readonly long[] maxValue = new long[SKIP_INDEX_MAX_LEVEL];
        internal readonly int[] docCount = new int[SKIP_INDEX_MAX_LEVEL];
        internal int levels = 1;
        public override void Advance(int target)
        {
            if (target > entry.maxDocId)
            {
                // skipper is exhausted
                for (int i = 0; i < SKIP_INDEX_MAX_LEVEL; i++)
                {
                    minDocID[i] = maxDocID[i] = DocIdSetIterator.NO_MORE_DOCS;
                }
            }
            else
            {
                // find next interval
                if (!(target > maxDocID[0]))
                    Debug.Fail("target must be bigger that current interval");
                while (true)
                {
                    levels = input.ReadByte();
                    if (!(levels <= SKIP_INDEX_MAX_LEVEL && levels > 0))
                        Debug.Fail("level out of range [" + levels + "]");
                    bool valid = true;
                    // check if current interval is competitive or we can jump to the next position
                    for (int level = levels - 1; level >= 0; level--)
                    {
                        if ((maxDocID[level] = input.ReadInt()) < target)
                        {
                            // the jump for the level
                            input.SkipBytes(SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level]);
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
                        while (levels < SKIP_INDEX_MAX_LEVEL && maxDocID[levels] >= target)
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

        private readonly DocValuesSkipperEntry entry;
        private readonly IndexInput input;
        public AnonymousDocValuesSkipper(DocValuesSkipperEntry entry, IndexInput input)
        {
            this.entry = entry;
            this.input = input;
        }
    }
}