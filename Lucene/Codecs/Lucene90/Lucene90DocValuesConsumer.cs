using static Lucene.Codecs.Lucene90.Lucene90DocValuesFormat;
using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene90;
internal sealed class Lucene90DocValuesConsumer : DocValuesConsumer
{
    internal Lucene.Store.IndexOutput data, meta, skipIndex, disiData;
    internal readonly int maxDoc;
    private byte[] termsDictBuffer;
    private readonly int skipIndexIntervalSize;
    /// <summary>
    /// expert: Creates a new writer
    /// </summary>
    public Lucene90DocValuesConsumer(SegmentWriteState state, int skipIndexIntervalSize, string dataCodec, string dataExtension, string metaCodec, string metaExtension, string skipIndexCodec, string skipIndexExtension, string disiCodec, string disiExtension)
    {
        this.termsDictBuffer = new byte[1 << 14];
        try
        {
            string dataName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dataExtension);
            data = state.directory.CreateOutput(dataName, state.context);
            CodecUtil.WriteIndexHeader(data, dataCodec, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, metaExtension);
            meta = state.directory.CreateOutput(metaName, state.context);
            CodecUtil.WriteIndexHeader(meta, metaCodec, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string skipIndexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, skipIndexExtension);
            skipIndex = state.directory.CreateOutput(skipIndexName, state.context);
            CodecUtil.WriteIndexHeader(skipIndex, skipIndexCodec, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string disiName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, disiExtension);
            disiData = state.directory.CreateOutput(disiName, state.context);
            CodecUtil.WriteIndexHeader(disiData, disiCodec, Lucene90DocValuesFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            maxDoc = state.segmentInfo.MaxDoc();
            this.skipIndexIntervalSize = skipIndexIntervalSize;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override void Dispose()
    {
        try
        {
            try
            {
                if (meta != null)
                {
                    // write EOF marker
                    meta.WriteInt(-1);
                    // write checksum
                    CodecUtil.WriteFooter(meta);
                }

                if (data != null)
                {
                    // write checksum
                    CodecUtil.WriteFooter(data);
                }

                if (skipIndex != null)
                {
                    // write checksum
                    CodecUtil.WriteFooter(skipIndex);
                }

                if (disiData != null)
                {
                    CodecUtil.WriteFooter(disiData); // write checksum
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, data, meta, skipIndex, disiData);
                throw;
            }

            IOUtils.Dispose(data, meta, skipIndex, disiData);
        }
        finally
        {
            meta = data = skipIndex = disiData = null;
        }
    }

    /// <summary>
    /// Writes a sparse field's {@link IndexedDISI} to the {@code .dvp} file and records its offset,
    /// length and shape in the metadata.
    /// </summary>
    private void WriteDISI(DocIdSetIterator values)
    {
        long offset = disiData.GetFilePointer();
        meta.WriteLong(offset); // docsWithFieldOffset (into .dvp)
        short jumpTableEntryCount = IndexedDISI.WriteBitSet(values, disiData, IndexedDISI.DEFAULT_DENSE_RANK_POWER);
        meta.WriteLong(disiData.GetFilePointer() - offset); // docsWithFieldLength (region in .dvp)
        meta.WriteShort(jumpTableEntryCount);
        meta.WriteByte(IndexedDISI.DEFAULT_DENSE_RANK_POWER);
    }

    public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        meta.WriteInt(field.number);
        meta.WriteByte(Lucene90DocValuesFormat.NUMERIC);
        DocValuesProducer producer = new AnonymousEmptyDocValuesProducer(valuesProducer);
        bool valuesFromSkipper = false;
        if (field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
        {
            valuesFromSkipper = WriteSkipIndex(field, producer);
        }

        WriteValues(field, producer, false, valuesFromSkipper);
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            return DocValues.Singleton(valuesProducer.GetNumeric(field));
        }

        private readonly DocValuesProducer valuesProducer;
        public AnonymousEmptyDocValuesProducer(DocValuesProducer valuesProducer)
        {
            this.valuesProducer = valuesProducer;
        }
    }

    private class MinMaxTracker
    {
        internal long min, max, numValues, spaceInBits;
        internal MinMaxTracker()
        {
            Reset();
            spaceInBits = 0;
        }

        private void Reset()
        {
            min = long.MaxValue;
            max = long.MinValue;
            numValues = 0;
        }

        /// <summary>
        /// Accumulate a new value.
        /// </summary>
        internal virtual void Update(long v)
        {
            min = Math.Min(min, v);
            max = Math.Max(max, v);
            ++numValues;
        }

        /// <summary>
        /// Accumulate state from another tracker.
        /// </summary>
        internal virtual void Update(MinMaxTracker other)
        {
            min = Math.Min(min, other.min);
            max = Math.Max(max, other.max);
            numValues += other.numValues;
        }

        /// <summary>
        /// Update the required space.
        /// </summary>
        internal virtual void Finish()
        {
            if (max > min)
            {
                spaceInBits += DirectWriter.UnsignedBitsRequired(max - min) * numValues;
            }
        }

        /// <summary>
        /// Update space usage and get ready for accumulating values for the next block.
        /// </summary>
        internal virtual void NextBlock()
        {
            Finish();
            Reset();
        }
    }

    private class SkipAccumulator
    {
        internal int minDocID;
        internal int maxDocID;
        internal int docCount;
        internal long minValue;
        internal long maxValue;
        internal SkipAccumulator(int docID)
        {
            minDocID = docID;
            minValue = long.MaxValue;
            maxValue = long.MinValue;
            docCount = 0;
        }

        internal virtual bool IsDone(int skipIndexIntervalSize, int valueCount, long nextValue, int nextDoc)
        {
            if (docCount < skipIndexIntervalSize)
            {
                return false;
            }

            // Once we reach the interval size, we will keep accepting documents if
            // - next doc value is not a multi-value
            // - current accumulator only contains a single value and next value is the same value
            // - the accumulator is dense and the next doc keeps the density (no gaps)
            return valueCount > 1 || minValue != maxValue || minValue != nextValue || docCount != nextDoc - minDocID;
        }

        internal virtual void Accumulate(long value)
        {
            minValue = Math.Min(minValue, value);
            maxValue = Math.Max(maxValue, value);
        }

        internal virtual void Accumulate(SkipAccumulator other)
        {
            if (Asserts.Enabled && !(minDocID <= other.minDocID && maxDocID < other.maxDocID))
                throw new InvalidOperationException("minDocID<=other.minDocID&&maxDocID<other.maxDocID");
            maxDocID = other.maxDocID;
            minValue = Math.Min(minValue, other.minValue);
            maxValue = Math.Max(maxValue, other.maxValue);
            docCount += other.docCount;
        }

        internal virtual void NextDoc(int docID)
        {
            maxDocID = docID;
            ++docCount;
        }

        public static SkipAccumulator Merge(IList<SkipAccumulator> list, int index, int length)
        {
            SkipAccumulator acc = new SkipAccumulator(list[index].minDocID);
            for (int i = 0; i < length; i++)
            {
                acc.Accumulate(list[index + i]);
            }

            return acc;
        }
    }

    /// <summary>
    /// Writes the skip index of the field and returns whether its values can be read back from the
    /// skip index, i.e. every document has exactly one value and every interval holds a single value.
    /// </summary>
    private bool WriteSkipIndex(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE))
            throw new InvalidOperationException("field.DocValuesSkipIndexType()!=DocValuesSkipIndexType.NONE");
        long start = skipIndex.GetFilePointer();
        SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
        long globalMaxValue = long.MinValue;
        long globalMinValue = long.MaxValue;
        int globalDocCount = 0;
        int globalMaxValueCount = 0;
        int maxDocId = -1;
        bool singleValueIntervals = true;
        IList<SkipAccumulator> accumulators = new List<SkipAccumulator>();
        SkipAccumulator accumulator = null;
        int maxAccumulators = 1 << (SKIP_INDEX_LEVEL_SHIFT * (SKIP_INDEX_MAX_LEVEL - 1));
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            int valueCount = values.DocValueCount();
            long firstValue = values.NextValue();
            globalMaxValueCount = Math.Max(globalMaxValueCount, valueCount);
            if (accumulator != null && accumulator.IsDone(skipIndexIntervalSize, valueCount, firstValue, doc))
            {
                singleValueIntervals &= accumulator.minValue == accumulator.maxValue;
                globalMaxValue = Math.Max(globalMaxValue, accumulator.maxValue);
                globalMinValue = Math.Min(globalMinValue, accumulator.minValue);
                globalDocCount += accumulator.docCount;
                maxDocId = accumulator.maxDocID;
                accumulator = null;
                if (accumulators.Count == maxAccumulators)
                {
                    WriteLevels(accumulators);
                    accumulators.Clear();
                }
            }

            if (accumulator == null)
            {
                accumulator = new SkipAccumulator(doc);
                accumulators.Add(accumulator);
            }

            accumulator.NextDoc(doc);
            accumulator.Accumulate(firstValue);
            for (int i = 1; i < valueCount; ++i)
            {
                accumulator.Accumulate(values.NextValue());
            }
        }

        if (accumulators.IsEmpty() == false)
        {
            singleValueIntervals &= accumulator.minValue == accumulator.maxValue;
            globalMaxValue = Math.Max(globalMaxValue, accumulator.maxValue);
            globalMinValue = Math.Min(globalMinValue, accumulator.minValue);
            globalDocCount += accumulator.docCount;
            maxDocId = accumulator.maxDocID;
            WriteLevels(accumulators);
        }

        // record the start in meta
        meta.WriteLong(start);
        // record the length
        meta.WriteLong(skipIndex.GetFilePointer() - start);
        if (Asserts.Enabled && !(globalDocCount == 0 || globalMaxValue >= globalMinValue))
            throw new InvalidOperationException("globalDocCount==0||globalMaxValue>=globalMinValue");
        meta.WriteLong(globalMaxValue);
        meta.WriteLong(globalMinValue);
        if (Asserts.Enabled && !(globalDocCount <= maxDocId + 1))
            throw new InvalidOperationException("globalDocCount<=maxDocId+1");
        meta.WriteInt(globalDocCount);
        meta.WriteInt(maxDocId);
        meta.WriteInt(globalMaxValueCount);
        // A constant field is already encoded without per-document data, and it is cheaper to read.
        return singleValueIntervals && globalDocCount == maxDoc && globalMaxValueCount == 1 && globalMinValue != globalMaxValue;
    }

    private void WriteLevels(IList<SkipAccumulator> accumulators)
    {
        IList<IList<SkipAccumulator>> accumulatorsLevels = new List<IList<SkipAccumulator>>(SKIP_INDEX_MAX_LEVEL);
        accumulatorsLevels.Add(accumulators);
        for (int i = 0; i < SKIP_INDEX_MAX_LEVEL - 1; i++)
        {
            accumulatorsLevels.Add(BuildLevel(accumulatorsLevels[i]));
        }

        int totalAccumulators = accumulators.Count;
        for (int index = 0; index < totalAccumulators; index++)
        {
            // compute how many levels we need to write for the current accumulator
            int levels = GetLevels(index, totalAccumulators);
            // write the number of levels
            skipIndex.WriteByte((byte)(levels));
            // write intervals in reverse order. This is done so we don't
            // need to read all of them in case of slipping
            for (int level = levels - 1; level >= 0; level--)
            {
                SkipAccumulator accumulator = accumulatorsLevels[level][index >> (SKIP_INDEX_LEVEL_SHIFT * level)];
                skipIndex.WriteInt(accumulator.maxDocID);
                skipIndex.WriteInt(accumulator.minDocID);
                skipIndex.WriteLong(accumulator.maxValue);
                skipIndex.WriteLong(accumulator.minValue);
                skipIndex.WriteInt(accumulator.docCount);
            }
        }
    }

    private static IList<SkipAccumulator> BuildLevel(IList<SkipAccumulator> accumulators)
    {
        int levelSize = 1 << SKIP_INDEX_LEVEL_SHIFT;
        IList<SkipAccumulator> collector = new List<SkipAccumulator>();
        for (int i = 0; i < accumulators.Count - levelSize + 1; i += levelSize)
        {
            collector.Add(SkipAccumulator.Merge(accumulators, i, levelSize));
        }

        return collector;
    }

    private static int GetLevels(int index, int size)
    {
        if (Integer.NumberOfTrailingZeros(index) >= SKIP_INDEX_LEVEL_SHIFT)
        {
            // TODO: can we do it in constant time rather than linearly with SKIP_INDEX_MAX_LEVEL?
            int left = size - index;
            for (int level = SKIP_INDEX_MAX_LEVEL - 1; level > 0; level--)
            {
                int numberIntervals = 1 << (SKIP_INDEX_LEVEL_SHIFT * level);
                if (left >= numberIntervals && index % numberIntervals == 0)
                {
                    return level + 1;
                }
            }
        }

        return 1;
    }

    private long[] WriteValues(FieldInfo field, DocValuesProducer valuesProducer, bool ords, bool valuesFromSkipper)
    {
        if (valuesFromSkipper)
        {
            meta.WriteLong(-3); // docsWithFieldOffset
            meta.WriteLong(0L); // docsWithFieldLength
            meta.WriteShort((short)-1); // jumpTableEntryCount
            meta.WriteByte(unchecked((byte)-1)); // denseRankPower
            meta.WriteLong(maxDoc); // numValues
            meta.WriteInt(-1); // tablesize
            meta.WriteByte((byte)0); // numBitsPerValue
            meta.WriteLong(0L); // min
            meta.WriteLong(1L); // gcd
            meta.WriteLong(data.GetFilePointer()); // valueOffset
            meta.WriteLong(0L); // valuesLength
            meta.WriteLong(-1L); // jumpTableOffset
            return new long[] { maxDoc, maxDoc };
        }

        SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
        long firstValue;
        if (values.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            firstValue = values.NextValue();
        }
        else
        {
            firstValue = 0L;
        }

        values = valuesProducer.GetSortedNumeric(field);
        int numDocsWithValue = 0;
        MinMaxTracker minMax = new MinMaxTracker();
        MinMaxTracker blockMinMax = new MinMaxTracker();
        long gcd = 0;
        LongHashSet uniqueValues = ords ? null : new LongHashSet();
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long v = values.NextValue();
                if (gcd != 1)
                {
                    if (v < long.MinValue / 2 || v > long.MaxValue / 2)
                    {
                        // in that case v - minValue might overflow and make the GCD computation return
                        // wrong results. Since these extreme values are unlikely, we just discard
                        // GCD computation for them
                        gcd = 1;
                    }
                    else
                    {
                        gcd = MathUtil.Gcd(gcd, v - firstValue);
                    }
                }

                blockMinMax.Update(v);
                if (blockMinMax.numValues == NUMERIC_BLOCK_SIZE)
                {
                    minMax.Update(blockMinMax);
                    blockMinMax.NextBlock();
                }

                if (uniqueValues != null && uniqueValues.Add(v) && uniqueValues.Count() > 256)
                {
                    uniqueValues = null;
                }
            }

            numDocsWithValue++;
        }

        minMax.Update(blockMinMax);
        minMax.Finish();
        blockMinMax.Finish();
        if (ords && minMax.numValues > 0)
        {
            if (minMax.min != 0)
            {
                throw new InvalidOperationException("The min value for ordinals should always be 0, got " + minMax.min);
            }

            if (minMax.max != 0 && gcd != 1)
            {
                throw new InvalidOperationException("GCD compression should never be used on ordinals, found gcd=" + gcd);
            }
        }

        long numValues = minMax.numValues;
        long min = minMax.min;
        long max = minMax.max;
        if (Asserts.Enabled && !(blockMinMax.spaceInBits <= minMax.spaceInBits))
            throw new InvalidOperationException("blockMinMax.spaceInBits<=minMax.spaceInBits");
        if (numDocsWithValue == 0)
        {
            // meta[-2, 0]: No documents with values
            // docsWithFieldOffset
            meta.WriteLong(-2);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte(unchecked((byte)(-1)));
        }
        else if (numDocsWithValue == maxDoc)
        {
            // meta[-1, 0]: All documents has values
            // docsWithFieldOffset
            meta.WriteLong(-1);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte(unchecked((byte)(-1)));
        }
        else
        {
            // meta[data.offset, data.length]: IndexedDISI structure for documents with values
            values = valuesProducer.GetSortedNumeric(field);
            WriteDISI(values);
        }

        meta.WriteLong(numValues);
        int numBitsPerValue;
        bool doBlocks = false;
        LongIntHashMap encode = null;
        if (min >= max)
        {
            // meta[-1]: All values are 0
            numBitsPerValue = 0;
            // tablesize
            meta.WriteInt(-1);
        }
        else
        {
            if (uniqueValues != null && uniqueValues.Size() > 1 && DirectWriter.UnsignedBitsRequired(uniqueValues.Size() - 1) < DirectWriter.UnsignedBitsRequired((max - min) / gcd))
            {
                numBitsPerValue = DirectWriter.UnsignedBitsRequired(uniqueValues.Count() - 1);
                long[] sortedUniqueValues = uniqueValues.ToArray();
                DummyArrays.Sort(sortedUniqueValues);
                // tablesize
                meta.WriteInt(sortedUniqueValues.Length);
                foreach (long v in sortedUniqueValues)
                {
                    // table[] entry
                    meta.WriteLong(v);
                }

                encode = new LongIntHashMap();
                for (int i = 0; i < sortedUniqueValues.Length; ++i)
                {
                    encode.Put(sortedUniqueValues[i], i);
                }

                min = 0;
                gcd = 1;
            }
            else
            {
                uniqueValues = null;
                // we do blocks if that appears to save 10+% storage
                doBlocks = minMax.spaceInBits > 0 && (double)(blockMinMax.spaceInBits) / minMax.spaceInBits <= 0.9;
                if (doBlocks)
                {
                    numBitsPerValue = 0xFF;
                    // tablesize
                    meta.WriteInt(-2 - NUMERIC_BLOCK_SHIFT);
                }
                else
                {
                    numBitsPerValue = DirectWriter.UnsignedBitsRequired((max - min) / gcd);
                    if (gcd == 1 && min > 0 && DirectWriter.UnsignedBitsRequired(max) == DirectWriter.UnsignedBitsRequired(max - min))
                    {
                        min = 0;
                    }

                    // tablesize
                    meta.WriteInt(-1);
                }
            }
        }

        meta.WriteByte((byte)(numBitsPerValue));
        meta.WriteLong(min);
        meta.WriteLong(gcd);
        long startOffset = data.GetFilePointer();
        // valueOffset
        meta.WriteLong(startOffset);
        long jumpTableOffset = -1;
        if (doBlocks)
        {
            jumpTableOffset = WriteValuesMultipleBlocks(valuesProducer.GetSortedNumeric(field), gcd);
        }
        else if (numBitsPerValue != 0)
        {
            WriteValuesSingleBlock(valuesProducer.GetSortedNumeric(field), numValues, numBitsPerValue, min, gcd, encode);
        }

        // valuesLength
        meta.WriteLong(data.GetFilePointer() - startOffset);
        meta.WriteLong(jumpTableOffset);
        return new long[]
        {
            numDocsWithValue,
            numValues
        };
    }

    private void WriteValuesSingleBlock(SortedNumericDocValues values, long numValues, int numBitsPerValue, long min, long gcd, LongIntHashMap encode)
    {
        DirectWriter writer = DirectWriter.GetInstance(data, numValues, numBitsPerValue);
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long v = values.NextValue();
                if (encode == null)
                {
                    writer.Add((v - min) / gcd);
                }
                else
                {
                    writer.Add(encode[v]);
                }
            }
        }

        writer.Finish();
    }

    // Returns the offset to the jump-table for vBPV
    private long WriteValuesMultipleBlocks(SortedNumericDocValues values, long gcd)
    {
        long[] offsets = new long[ArrayUtil.Oversize(1, sizeof(long))];
        int offsetsIndex = 0;
        long[] buffer = new long[NUMERIC_BLOCK_SIZE];
        ByteBuffersDataOutput encodeBuffer = ByteBuffersDataOutput.NewResettableInstance();
        int upTo = 0;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                buffer[upTo++] = values.NextValue();
                if (upTo == NUMERIC_BLOCK_SIZE)
                {
                    offsets = ArrayUtil.Grow(offsets, offsetsIndex + 1);
                    offsets[offsetsIndex++] = data.GetFilePointer();
                    WriteBlock(buffer, NUMERIC_BLOCK_SIZE, gcd, encodeBuffer);
                    upTo = 0;
                }
            }
        }

        if (upTo > 0)
        {
            offsets = ArrayUtil.Grow(offsets, offsetsIndex + 1);
            offsets[offsetsIndex++] = data.GetFilePointer();
            WriteBlock(buffer, upTo, gcd, encodeBuffer);
        }

        // All blocks has been written. Flush the offset jump-table
        long offsetsOrigo = data.GetFilePointer();
        for (int i = 0; i < offsetsIndex; i++)
        {
            data.WriteLong(offsets[i]);
        }

        data.WriteLong(offsetsOrigo);
        return offsetsOrigo;
    }

    private void WriteBlock(long[] values, int length, long gcd, ByteBuffersDataOutput buffer)
    {
        if (Asserts.Enabled && !(length > 0))
            throw new InvalidOperationException("length>0");
        long min = values[0];
        long max = values[0];
        for (int i = 1; i < length; ++i)
        {
            long v = values[i];
            if (Asserts.Enabled && !(MathUtils.FloorMod(values[i] - min, gcd) == 0))
                throw new InvalidOperationException("Math.FloorMod(values[i]-min,gcd)==0");
            min = Math.Min(min, v);
            max = Math.Max(max, v);
        }

        if (min == max)
        {
            data.WriteByte((byte)(0));
            data.WriteLong(min);
        }
        else
        {
            int bitsPerValue = DirectWriter.UnsignedBitsRequired((max - min) / gcd);
            buffer.Reset();
            if (Asserts.Enabled && !(buffer.Size() == 0))
                throw new InvalidOperationException("buffer.Count==0");
            DirectWriter w = DirectWriter.GetInstance(buffer, length, bitsPerValue);
            for (int i = 0; i < length; ++i)
            {
                w.Add((values[i] - min) / gcd);
            }

            w.Finish();
            data.WriteByte((byte)(bitsPerValue));
            data.WriteLong(min);
            data.WriteInt(checked((int)buffer.Size()));
            buffer.CopyTo(data);
        }
    }

    public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        meta.WriteInt(field.number);
        meta.WriteByte(Lucene90DocValuesFormat.BINARY);
        BinaryDocValues values = valuesProducer.GetBinary(field);
        long start = data.GetFilePointer();
        // dataOffset
        meta.WriteLong(start);
        int numDocsWithField = 0;
        int minLength = int.MaxValue;
        int maxLength = 0;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            numDocsWithField++;
            BytesRef v = values.BinaryValue();
            int length = v.length;
            data.WriteBytes(v.bytes, v.offset, v.length);
            minLength = Math.Min(length, minLength);
            maxLength = Math.Max(length, maxLength);
        }

        if (Asserts.Enabled && !(numDocsWithField <= maxDoc))
            throw new InvalidOperationException("numDocsWithField<=maxDoc");
        // dataLength
        meta.WriteLong(data.GetFilePointer() - start);
        if (numDocsWithField == 0)
        {
            // docsWithFieldOffset
            meta.WriteLong(-2);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte(unchecked((byte)(-1)));
        }
        else if (numDocsWithField == maxDoc)
        {
            // docsWithFieldOffset
            meta.WriteLong(-1);
            // docsWithFieldLength
            meta.WriteLong(0L);
            // jumpTableEntryCount
            meta.WriteShort((short)(-1));
            // denseRankPower
            meta.WriteByte(unchecked((byte)(-1)));
        }
        else
        {
            values = valuesProducer.GetBinary(field);
            WriteDISI(values);
        }

        meta.WriteInt(numDocsWithField);
        meta.WriteInt(minLength);
        meta.WriteInt(maxLength);
        if (maxLength > minLength)
        {
            start = data.GetFilePointer();
            meta.WriteLong(start);
            meta.WriteVInt(DIRECT_MONOTONIC_BLOCK_SHIFT);
            DirectMonotonicWriter writer = DirectMonotonicWriter.GetInstance(meta, data, numDocsWithField + 1, DIRECT_MONOTONIC_BLOCK_SHIFT);
            long addr = 0;
            writer.Add(addr);
            values = valuesProducer.GetBinary(field);
            for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
            {
                addr += values.BinaryValue().length;
                writer.Add(addr);
            }

            writer.Finish();
            meta.WriteLong(data.GetFilePointer() - start);
        }
    }

    public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        meta.WriteInt(field.number);
        meta.WriteByte(Lucene90DocValuesFormat.SORTED);
        DoAddSortedField(field, valuesProducer, false);
    }

    private void DoAddSortedField(FieldInfo field, DocValuesProducer valuesProducer, bool addTypeByte)
    {
        DocValuesProducer producer = new AnonymousEmptyDocValuesProducer1(valuesProducer);
        bool valuesFromSkipper = false;
        if (field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
        {
            valuesFromSkipper = WriteSkipIndex(field, producer);
        }

        if (addTypeByte)
        {
            // multiValued (0 = singleValued)
            meta.WriteByte((byte)(0));
        }

        WriteValues(field, producer, true, valuesFromSkipper);
        AddTermsDict(DocValues.Singleton(valuesProducer.GetSorted(field)));
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        public override long LongValue()
        {
            return sorted.OrdValue();
        }

        public override bool AdvanceExact(int target)
        {
            return sorted.AdvanceExact(target);
        }

        public override int DocID()
        {
            return sorted.DocID();
        }

        public override int NextDoc()
        {
            return sorted.NextDoc();
        }

        public override int Advance(int target)
        {
            return sorted.Advance(target);
        }

        public override long Cost()
        {
            return sorted.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            sorted.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return sorted.DocIDRunEnd();
        }

        private readonly SortedDocValues sorted;
        public AnonymousNumericDocValues(SortedDocValues sorted)
        {
            this.sorted = sorted;
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer1 : EmptyDocValuesProducer
    {
        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            SortedDocValues sorted = valuesProducer.GetSorted(field);
            NumericDocValues sortedOrds = new AnonymousNumericDocValues(sorted);
            return DocValues.Singleton(sortedOrds);
        }

        private readonly DocValuesProducer valuesProducer;
        public AnonymousEmptyDocValuesProducer1(DocValuesProducer valuesProducer)
        {
            this.valuesProducer = valuesProducer;
        }
    }

    private void AddTermsDict(SortedSetDocValues values)
    {
        long size = values.GetValueCount();
        meta.WriteVLong(size);
        int blockMask = Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_MASK;
        int shift = Lucene90DocValuesFormat.TERMS_DICT_BLOCK_LZ4_SHIFT;
        meta.WriteInt(DIRECT_MONOTONIC_BLOCK_SHIFT);
        ByteBuffersDataOutput addressBuffer = new ByteBuffersDataOutput();
        ByteBuffersIndexOutput addressOutput = new ByteBuffersIndexOutput(addressBuffer, "temp", "temp");
        long numBlocks = (size + blockMask) >>> shift;
        DirectMonotonicWriter writer = DirectMonotonicWriter.GetInstance(meta, addressOutput, numBlocks, DIRECT_MONOTONIC_BLOCK_SHIFT);
        BytesRefBuilder previous = new BytesRefBuilder();
        long ord = 0;
        long start = data.GetFilePointer();
        int maxLength = 0, maxBlockLength = 0;
        Lucene.Index.TermsEnum iterator = values.TermsEnum();
        LZ4.FastCompressionHashTable ht = new LZ4.FastCompressionHashTable();
        ByteArrayDataOutput bufferedOutput = new ByteArrayDataOutput(termsDictBuffer);
        int dictLength = 0;
        for (BytesRef term = iterator.Next(); term != null; term = iterator.Next())
        {
            if ((ord & blockMask) == 0)
            {
                if (ord != 0)
                {
                    // flush the previous block
                    int uncompressedLength = CompressAndGetTermsDictBlockLength(bufferedOutput, dictLength, ht);
                    maxBlockLength = Math.Max(maxBlockLength, uncompressedLength);
                    bufferedOutput.Reset(termsDictBuffer);
                }

                writer.Add(data.GetFilePointer() - start);
                // Write the first term both to the index output, and to the buffer where we'll use it as a
                // dictionary for compression
                data.WriteVInt(term.length);
                data.WriteBytes(term.bytes, term.offset, term.length);
                bufferedOutput = MaybeGrowBuffer(bufferedOutput, term.length);
                bufferedOutput.WriteBytes(term.bytes, term.offset, term.length);
                dictLength = term.length;
            }
            else
            {
                int prefixLength = StringHelper.BytesDifference(previous.Get(), term);
                int suffixLength = term.length - prefixLength;
                // terms are unique
                if (Asserts.Enabled && !(suffixLength > 0))
                    throw new InvalidOperationException("suffixLength>0");
                // Will write (suffixLength + 1 byte + 2 vint) bytes. Grow the buffer in need.
                bufferedOutput = MaybeGrowBuffer(bufferedOutput, suffixLength + 11);
                bufferedOutput.WriteByte((byte)((Math.Min(prefixLength, 15) | (Math.Min(15, suffixLength - 1) << 4))));
                if (prefixLength >= 15)
                {
                    bufferedOutput.WriteVInt(prefixLength - 15);
                }

                if (suffixLength >= 16)
                {
                    bufferedOutput.WriteVInt(suffixLength - 16);
                }

                bufferedOutput.WriteBytes(term.bytes, term.offset + prefixLength, suffixLength);
            }

            maxLength = Math.Max(maxLength, term.length);
            previous.CopyBytes(term);
            ++ord;
        }

        // Compress and write out the last block
        if (bufferedOutput.GetPosition() > dictLength)
        {
            int uncompressedLength = CompressAndGetTermsDictBlockLength(bufferedOutput, dictLength, ht);
            maxBlockLength = Math.Max(maxBlockLength, uncompressedLength);
        }

        writer.Finish();
        meta.WriteInt(maxLength);
        // Write one more int for storing max block length.
        meta.WriteInt(maxBlockLength);
        meta.WriteLong(start);
        meta.WriteLong(data.GetFilePointer() - start);
        start = data.GetFilePointer();
        addressBuffer.CopyTo(data);
        meta.WriteLong(start);
        meta.WriteLong(data.GetFilePointer() - start);
        // Now write the reverse terms index
        WriteTermsIndex(values);
    }

    private int CompressAndGetTermsDictBlockLength(ByteArrayDataOutput bufferedOutput, int dictLength, LZ4.FastCompressionHashTable ht)
    {
        int uncompressedLength = bufferedOutput.GetPosition() - dictLength;
        data.WriteVInt(uncompressedLength);
        LZ4.CompressWithDictionary(termsDictBuffer, 0, dictLength, uncompressedLength, data, ht);
        return uncompressedLength;
    }

    private ByteArrayDataOutput MaybeGrowBuffer(ByteArrayDataOutput bufferedOutput, int termLength)
    {
        int pos = bufferedOutput.GetPosition(), originalLength = termsDictBuffer.Length;
        if (pos + termLength >= originalLength - 1)
        {
            termsDictBuffer = ArrayUtil.Grow(termsDictBuffer, originalLength + termLength);
            bufferedOutput = new ByteArrayDataOutput(termsDictBuffer, pos, termsDictBuffer.Length - pos);
        }

        return bufferedOutput;
    }

    private void WriteTermsIndex(SortedSetDocValues values)
    {
        long size = values.GetValueCount();
        meta.WriteInt(Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_SHIFT);
        long start = data.GetFilePointer();
        long numBlocks = 1L + ((size + Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_MASK) >>> Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_SHIFT);
        ByteBuffersDataOutput addressBuffer = new ByteBuffersDataOutput();
        DirectMonotonicWriter writer;
        using (ByteBuffersIndexOutput addressOutput = new ByteBuffersIndexOutput(addressBuffer, "temp", "temp"))
        {
            writer = DirectMonotonicWriter.GetInstance(meta, addressOutput, numBlocks, DIRECT_MONOTONIC_BLOCK_SHIFT);
            Lucene.Index.TermsEnum iterator = values.TermsEnum();
            BytesRefBuilder previous = new BytesRefBuilder();
            long offset = 0;
            long ord = 0;
            for (BytesRef term = iterator.Next(); term != null; term = iterator.Next())
            {
                if ((ord & Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_MASK) == 0)
                {
                    writer.Add(offset);
                    int sortKeyLength;
                    if (ord == 0)
                    {
                        // no previous term: no bytes to write
                        sortKeyLength = 0;
                    }
                    else
                    {
                        sortKeyLength = StringHelper.SortKeyLength(previous.Get(), term);
                    }

                    offset += sortKeyLength;
                    data.WriteBytes(term.bytes, term.offset, sortKeyLength);
                }
                else if ((ord & Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_MASK) == Lucene90DocValuesFormat.TERMS_DICT_REVERSE_INDEX_MASK)
                {
                    previous.CopyBytes(term);
                }

                ++ord;
            }

            writer.Add(offset);
            writer.Finish();
            meta.WriteLong(start);
            meta.WriteLong(data.GetFilePointer() - start);
            start = data.GetFilePointer();
            addressBuffer.CopyTo(data);
            meta.WriteLong(start);
            meta.WriteLong(data.GetFilePointer() - start);
        }
    }

    public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        meta.WriteInt(field.number);
        meta.WriteByte(Lucene90DocValuesFormat.SORTED_NUMERIC);
        DoAddSortedNumericField(field, valuesProducer, false);
    }

    private void DoAddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer, bool ords)
    {
        bool valuesFromSkipper = false;
        if (field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
        {
            valuesFromSkipper = WriteSkipIndex(field, valuesProducer);
        }

        if (ords)
        {
            // multiValued (1 = multiValued)
            meta.WriteByte((byte)(1));
        }

        long[] stats = WriteValues(field, valuesProducer, ords, valuesFromSkipper);
        int numDocsWithField = checked((int)stats[0]);
        long numValues = stats[1];
        if (Asserts.Enabled && !(numValues >= numDocsWithField))
            throw new InvalidOperationException("numValues>=numDocsWithField");
        meta.WriteInt(numDocsWithField);
        if (numValues > numDocsWithField)
        {
            long start = data.GetFilePointer();
            meta.WriteLong(start);
            meta.WriteVInt(DIRECT_MONOTONIC_BLOCK_SHIFT);
            DirectMonotonicWriter addressesWriter = DirectMonotonicWriter.GetInstance(meta, data, numDocsWithField + 1L, DIRECT_MONOTONIC_BLOCK_SHIFT);
            long addr = 0;
            addressesWriter.Add(addr);
            SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
            for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
            {
                addr += values.DocValueCount();
                addressesWriter.Add(addr);
            }

            addressesWriter.Finish();
            meta.WriteLong(data.GetFilePointer() - start);
        }
    }

    private static bool IsSingleValued(SortedSetDocValues values)
    {
        if (DocValues.UnwrapSingleton(values) != null)
        {
            return true;
        }

        if (Asserts.Enabled && !(values.DocID() == -1))
            throw new InvalidOperationException("values.DocID()==-1");
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            int docValueCount = values.DocValueCount();
            if (Asserts.Enabled && !(docValueCount > 0))
                throw new InvalidOperationException("docValueCount>0");
            if (docValueCount > 1)
            {
                return false;
            }
        }

        return true;
    }

    public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        meta.WriteInt(field.number);
        meta.WriteByte(Lucene90DocValuesFormat.SORTED_SET);
        if (IsSingleValued(valuesProducer.GetSortedSet(field)))
        {
            DoAddSortedField(field, new AnonymousEmptyDocValuesProducer2(valuesProducer), true);
            return;
        }

        DoAddSortedNumericField(field, new AnonymousEmptyDocValuesProducer3(valuesProducer), true);
        AddTermsDict(valuesProducer.GetSortedSet(field));
    }

    private sealed class AnonymousEmptyDocValuesProducer2 : EmptyDocValuesProducer
    {
        private DocValuesProducer valuesProducer;

        public AnonymousEmptyDocValuesProducer2(DocValuesProducer valuesProducer)
        {
            this.valuesProducer = valuesProducer;
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            return SortedSetSelector.Wrap(valuesProducer.GetSortedSet(field), SortedSetSelector.Type.MIN);
        }
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        internal long[] ords = LongsRef.EMPTY_LONGS;
        internal int i, docValueCount;
        public override long NextValue()
        {
            return ords[i++];
        }

        public override int DocValueCount()
        {
            return docValueCount;
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return values.DocID();
        }

        public override int NextDoc()
        {
            int doc = values.NextDoc();
            if (doc != NO_MORE_DOCS)
            {
                docValueCount = values.DocValueCount();
                ords = ArrayUtil.Grow(ords, docValueCount);
                for (int j = 0; j < docValueCount; j++)
                {
                    ords[j] = values.NextOrd();
                }

                i = 0;
            }

            return doc;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return values.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            values.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return values.DocIDRunEnd();
        }

        private readonly SortedSetDocValues values;
        public AnonymousSortedNumericDocValues(SortedSetDocValues values)
        {
            this.values = values;
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer3 : EmptyDocValuesProducer
    {
        private DocValuesProducer valuesProducer;

        public AnonymousEmptyDocValuesProducer3(DocValuesProducer valuesProducer)
        {
            this.valuesProducer = valuesProducer;
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            SortedSetDocValues values = valuesProducer.GetSortedSet(field);
            return new AnonymousSortedNumericDocValues(values);
        }
    }
}
