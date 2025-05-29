using Org.Apache.Lucene.Util.Fst.FSTCompiler;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Compress;
using Org.Apache.Lucene.Util.Fst;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
public sealed class Lucene90BlockTreeTermsWriter : FieldsConsumer
{
    /// <summary>
    /// Suggested default value for the {@code minItemsInBlock} parameter to {@link
    /// #Lucene90BlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)}.
    /// </summary>
    public static readonly int DEFAULT_MIN_BLOCK_SIZE = 25;
    /// <summary>
    /// Suggested default value for the {@code maxItemsInBlock} parameter to {@link
    /// #Lucene90BlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)}.
    /// </summary>
    public static readonly int DEFAULT_MAX_BLOCK_SIZE = 48;
    private readonly Org.Apache.Lucene.Store.IndexOutput metaOut;
    private readonly Org.Apache.Lucene.Store.IndexOutput termsOut;
    private readonly Org.Apache.Lucene.Store.IndexOutput indexOut;
    internal readonly int maxDoc;
    internal readonly int minItemsInBlock;
    internal readonly int maxItemsInBlock;
    internal readonly int version;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    private readonly IList<ByteBuffersDataOutput> fields = new List();
    /// <summary>
    /// Create a new writer. The number of items (terms or sub-blocks) per block will aim to be between
    /// minItemsPerBlock and maxItemsPerBlock, though in some cases the blocks may be smaller than the
    /// min.
    /// </summary>
    public Lucene90BlockTreeTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter, int minItemsInBlock, int maxItemsInBlock) : this(state, postingsWriter, minItemsInBlock, maxItemsInBlock, Lucene90BlockTreeTermsReader.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Expert constructor that allows configuring the version, used for bw tests.
    /// </summary>
    public Lucene90BlockTreeTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter, int minItemsInBlock, int maxItemsInBlock, int version)
    {
        ValidateSettings(minItemsInBlock, maxItemsInBlock);
        this.minItemsInBlock = minItemsInBlock;
        this.maxItemsInBlock = maxItemsInBlock;
        if (version < Lucene90BlockTreeTermsReader.VERSION_START || version > Lucene90BlockTreeTermsReader.VERSION_CURRENT)
        {
            throw new ArgumentException("Expected version in range [" + Lucene90BlockTreeTermsReader.VERSION_START + ", " + Lucene90BlockTreeTermsReader.VERSION_CURRENT + "], but got " + version);
        }

        this.version = version;
        this.maxDoc = state.segmentInfo.MaxDoc();
        this.fieldInfos = state.fieldInfos;
        this.postingsWriter = postingsWriter;
        string termsName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene90BlockTreeTermsReader.TERMS_EXTENSION);
        termsOut = state.directory.CreateOutput(termsName, state.context);
        bool success = false;
        Org.Apache.Lucene.Store.IndexOutput metaOut = null, indexOut = null;
        try
        {
            CodecUtil.WriteIndexHeader(termsOut, Lucene90BlockTreeTermsReader.TERMS_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene90BlockTreeTermsReader.TERMS_INDEX_EXTENSION);
            indexOut = state.directory.CreateOutput(indexName, state.context);
            CodecUtil.WriteIndexHeader(indexOut, Lucene90BlockTreeTermsReader.TERMS_INDEX_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene90BlockTreeTermsReader.TERMS_META_EXTENSION);
            metaOut = state.directory.CreateOutput(metaName, state.context);
            CodecUtil.WriteIndexHeader(metaOut, Lucene90BlockTreeTermsReader.TERMS_META_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            // have consumer write its format/header
            postingsWriter.Init(metaOut, state);
            this.metaOut = metaOut;
            this.indexOut = indexOut;
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(metaOut, termsOut, indexOut);
            }
        }
    }

    /// <summary>
    /// Throws {@code IllegalArgumentException} if any of these settings is invalid.
    /// </summary>
    public static void ValidateSettings(int minItemsInBlock, int maxItemsInBlock)
    {
        if (minItemsInBlock <= 1)
        {
            throw new ArgumentException("minItemsInBlock must be >= 2; got " + minItemsInBlock);
        }

        if (minItemsInBlock > maxItemsInBlock)
        {
            throw new ArgumentException("maxItemsInBlock must be >= minItemsInBlock; got maxItemsInBlock=" + maxItemsInBlock + " minItemsInBlock=" + minItemsInBlock);
        }

        if (2 * (minItemsInBlock - 1) > maxItemsInBlock)
        {
            throw new ArgumentException("maxItemsInBlock must be at least 2*(minItemsInBlock-1); got maxItemsInBlock=" + maxItemsInBlock + " minItemsInBlock=" + minItemsInBlock);
        }
    }

    public override void Write(Fields fields, NormsProducer norms)
    {
        string lastField = null;
        foreach (string field in fields)
        {
            if (!(lastField == null || lastField.CompareTo(field) < 0))
                Debug.Fail("lastField==null||lastField.CompareTo(field)<0");
            lastField = field;
            // if (DEBUG) System.out.println("\nBTTW.write seg=" + segment + " field=" + field);
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                continue;
            }

            Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = new TermsWriter(fieldInfos.FieldInfo(field));
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                // if (DEBUG) System.out.println("write field=" + fieldInfo.name + " term=" +
                // ToStringUtils.bytesRefToString(term));
                termsWriter.Write(term, termsEnum, norms);
            }

            termsWriter.Finish(); // if (DEBUG) System.out.println("\nBTTW.write done seg=" + segment + " field=" + field);
        }
    }

    internal static long EncodeOutput(long fp, bool hasTerms, bool isFloor)
    {
        if (!(fp < (1L << 62)))
            Debug.Fail("fp<(1L<<62)");
        return (fp << 2) | (hasTerms ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_HAS_TERMS : 0) | (isFloor ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR : 0);
    }

    private class PendingEntry
    {
        public readonly bool isTerm;
        protected PendingEntry(bool isTerm)
        {
            this.isTerm = isTerm;
        }
    }

    private sealed class PendingTerm : PendingEntry
    {
        public readonly byte[] termBytes;
        // stats + metadata
        public readonly BlockTermState state;
        public PendingTerm(BytesRef term, BlockTermState state) : base(true)
        {
            this.termBytes = new byte[term.length];
            Array.Copy(term.bytes, term.offset, termBytes, 0, term.length);
            this.state = state;
        }

        public override string ToString()
        {
            return "TERM: " + ToStringUtils.BytesRefToString(termBytes);
        }
    }

    /// <summary>
    /// Encodes long value to variable length byte[], in MSB order. Use {@link
    /// FieldReader#readMSBVLong} to decode.
    /// 
    /// <p>Package private for testing
    /// </summary>
    internal static void WriteMSBVLong(long l, Org.Apache.Lucene.Store.DataOutput scratchBytes)
    {
        if (!(l >= 0))
            Debug.Fail("l>=0");
        // Keep zero bits on most significant byte to have more chance to get prefix bytes shared.
        // e.g. we expect 0x7FFF stored as [0x81, 0xFF, 0x7F] but not [0xFF, 0xFF, 0x40]
        int bytesNeeded = ((sizeof(long) * 8) - Long.NumberOfLeadingZeros(l) - 1) / 7 + 1;
        l <<= (sizeof(long) * 8) - bytesNeeded * 7;
        for (int i = 1; i < bytesNeeded; i++)
        {
            scratchBytes.WriteByte((byte)((((l >>> 57) & 0x7FL) | 0x80)));
            l = l << 7;
        }

        scratchBytes.WriteByte((byte)((((l >>> 57) & 0x7FL))));
    }

    private sealed class PendingBlock : PendingEntry
    {
        public readonly BytesRef prefix;
        public readonly long fp;
        public FST<BytesRef> index;
        public IList<FST<BytesRef>> subIndices;
        public readonly bool hasTerms;
        public readonly bool isFloor;
        public readonly int floorLeadByte;
        public PendingBlock(BytesRef prefix, long fp, bool hasTerms, bool isFloor, int floorLeadByte, IList<FST<BytesRef>> subIndices) : base(false)
        {
            this.prefix = prefix;
            this.fp = fp;
            this.hasTerms = hasTerms;
            this.isFloor = isFloor;
            this.floorLeadByte = floorLeadByte;
            this.subIndices = subIndices;
        }

        public override string ToString()
        {
            return "BLOCK: prefix=" + ToStringUtils.BytesRefToString(prefix);
        }

        public void CompileIndex(IList<PendingBlock> blocks, ByteBuffersDataOutput scratchBytes, IntsRefBuilder scratchIntsRef)
        {
            if (!((isFloor && blocks.Count > 1) || (isFloor == false && blocks.Count == 1)))
                Debug.Fail("isFloor=" + isFloor + " blocks=" + blocks);
            if (!(this == blocks[0]))
                Debug.Fail("this==blocks[0]");
            if (!(scratchBytes.Count() == 0))
                Debug.Fail("scratchBytes.Count==0");
            // write the leading vLong in MSB order for better outputs sharing in the FST
            if (this.pclass.version >= Lucene90BlockTreeTermsReader.VERSION_MSB_VLONG_OUTPUT)
            {
                WriteMSBVLong(EncodeOutput(fp, hasTerms, isFloor), scratchBytes);
            }
            else
            {
                scratchBytes.WriteVLong(EncodeOutput(fp, hasTerms, isFloor));
            }

            if (isFloor)
            {
                scratchBytes.WriteVInt(blocks.Count - 1);
                for (int i = 1; i < blocks.Count; i++)
                {
                    PendingBlock sub = blocks[i];
                    if (!(sub.floorLeadByte != -1))
                        Debug.Fail("sub.floorLeadByte!=-1");
                    // if (DEBUG) {
                    //  System.out.println("    write floorLeadByte=" +
                    // Integer.toHexString(sub.floorLeadByte&0xff));
                    // }
                    scratchBytes.WriteByte((byte)(sub.floorLeadByte));
                    if (!(sub.fp > fp))
                        Debug.Fail("sub.fp>fp");
                    scratchBytes.WriteVLong((sub.fp - fp) << 1 | (sub.hasTerms ? 1 : 0));
                }
            }

            long estimateSize = prefix.length;
            foreach (PendingBlock block in blocks)
            {
                if (block.subIndices != null)
                {
                    foreach (FST<BytesRef> subIndex in block.subIndices)
                    {
                        estimateSize += subIndex.NumBytes();
                    }
                }
            }

            int estimateBitsRequired = PackedInts.BitsRequired(estimateSize);
            int pageBits = Math.Min(15, Math.Max(6, estimateBitsRequired));
            ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
            int fstVersion;
            if (this.pclass.version >= Lucene90BlockTreeTermsReader.VERSION_CURRENT)
            {
                fstVersion = FST.VERSION_CURRENT;
            }
            else
            {
                fstVersion = FST.VERSION_90;
            }

            FSTCompiler<BytesRef> fstCompiler = new FSTCompiler.Builder(FST.INPUT_TYPE.BYTE1, outputs).SuffixRAMLimitMB(0D).DataOutput(GetOnHeapReaderWriter(pageBits)).SetVersion(fstVersion).Build();
            // if (DEBUG) {
            //  System.out.println("  compile index for prefix=" + prefix);
            // }
            // indexBuilder.DEBUG = false;
            byte[] bytes = scratchBytes.ToArrayCopy();
            if (!(bytes.Length > 0))
                Debug.Fail("bytes.length>0");
            fstCompiler.Add(Util.ToIntsRef(prefix, scratchIntsRef), new BytesRef(bytes, 0, bytes.Length));
            scratchBytes.Reset();
            // Copy over index for all sub-blocks
            foreach (PendingBlock block in blocks)
            {
                if (block.subIndices != null)
                {
                    foreach (FST<BytesRef> subIndex in block.subIndices)
                    {
                        Append(fstCompiler, subIndex, scratchIntsRef);
                    }

                    block.subIndices = null;
                }
            }

            index = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
            if (!(subIndices == null))
                Debug.Fail("subIndices==null"); /*
      Writer w = new OutputStreamWriter(new FileOutputStream("out.dot"));
      Util.toDot(index, w, false, false);
      System.out.println("SAVED to out.dot");
      w.close();
      */
        }

        // TODO: maybe we could add bulk-add method to
        // Builder?  Takes FST and unions it w/ current
        // FST.
        private void Append(FSTCompiler<BytesRef> fstCompiler, FST<BytesRef> subIndex, IntsRefBuilder scratchIntsRef)
        {
            BytesRefFSTEnum<BytesRef> subIndexEnum = new BytesRefFSTEnum(subIndex);
            BytesRefFSTEnum.InputOutput<BytesRef> indexEnt;
            while ((indexEnt = subIndexEnum.Next()) != null)
            {
                // if (DEBUG) {
                //  System.out.println("      add sub=" + indexEnt.input + " " + indexEnt.input + " output="
                // + indexEnt.output);
                // }
                fstCompiler.Add(Util.ToIntsRef(indexEnt.input, scratchIntsRef), indexEnt.output);
            }
        }

        private readonly Lucene90BlockTreeTermsWriter pclass;
    }

    private readonly ByteBuffersDataOutput scratchBytes = ByteBuffersDataOutput.NewResettableInstance();
    private readonly IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
    private class StatsWriter
    {
        private readonly Org.Apache.Lucene.Store.DataOutput @out;
        private readonly bool hasFreqs;
        private int singletonCount;
        internal StatsWriter(Org.Apache.Lucene.Store.DataOutput @out, bool hasFreqs)
        {
            this.@out = @out;
            this.hasFreqs = hasFreqs;
        }

        internal virtual void Add(int df, long ttf)
        {
            // Singletons (DF==1, TTF==1) are run-length encoded
            if (df == 1 && (hasFreqs == false || ttf == 1))
            {
                singletonCount++;
            }
            else
            {
                Finish();
                @out.WriteVInt(df << 1);
                if (hasFreqs)
                {
                    @out.WriteVLong(ttf - df);
                }
            }
        }

        internal virtual void Finish()
        {
            if (singletonCount > 0)
            {
                @out.WriteVInt(((singletonCount - 1) << 1) | 1);
                singletonCount = 0;
            }
        }
    }

    internal class TermsWriter
    {
        private readonly FieldInfo fieldInfo;
        private long numTerms;
        internal readonly FixedBitSet docsSeen;
        internal long sumTotalTermFreq;
        internal long sumDocFreq;
        // Records index into pending where the current prefix at that
        // length "started"; for example, if current term starts with 't',
        // startsByPrefix[0] is the index into pending for the first
        // term/sub-block starting with 't'.  We use this to figure out when
        // to write a new block:
        private readonly BytesRefBuilder lastTerm = new BytesRefBuilder();
        private int[] prefixStarts = new int[8];
        // Pending stack of terms and blocks.  As terms arrive (in sorted order)
        // we append to this stack, and once the top of the stack has enough
        // terms starting with a common prefix, we write a new block with
        // those terms and replace those terms in the stack with a new block:
        private readonly IList<PendingEntry> pending = new List();
        // Reused in writeBlocks:
        private readonly IList<PendingBlock> newBlocks = new List();
        private PendingTerm firstPendingTerm;
        private PendingTerm lastPendingTerm;
        /// <summary>
        /// Writes the top count entries in pending, using prevTerm to compute the prefix.
        /// </summary>
        internal virtual void WriteBlocks(int prefixLength, int count)
        {
            if (!(count > 0))
                Debug.Fail("count>0");
            // if (DEBUG2) {
            //  BytesRef br = new BytesRef(lastTerm.bytes());
            //  br.length = prefixLength;
            //  System.out.println("writeBlocks: seg=" + segment + " prefix=" +
            // ToStringUtils.bytesRefToString(br) + " count=" + count);
            // }
            // Root block better write all remaining pending entries:
            if (!(prefixLength > 0 || count == pending.Count))
                Debug.Fail("prefixLength>0||count==pending.Count");
            int lastSuffixLeadLabel = -1;
            // True if we saw at least one term in this block (we record if a block
            // only points to sub-blocks in the terms index so we can avoid seeking
            // to it when we are looking for a term):
            bool hasTerms = false;
            bool hasSubBlocks = false;
            int start = pending.Count - count;
            int end = pending.Count;
            int nextBlockStart = start;
            int nextFloorLeadLabel = -1;
            for (int i = start; i < end; i++)
            {
                PendingEntry ent = pending[i];
                int suffixLeadLabel;
                if (ent.isTerm)
                {
                    PendingTerm term = (PendingTerm)(ent);
                    if (term.termBytes.Length == prefixLength)
                    {
                        // Suffix is 0, i.e. prefix 'foo' and term is
                        // 'foo' so the term has empty string suffix
                        // in this block
                        if (!(lastSuffixLeadLabel == -1))
                            Debug.Fail("i=" + i + " lastSuffixLeadLabel=" + lastSuffixLeadLabel);
                        suffixLeadLabel = -1;
                    }
                    else
                    {
                        suffixLeadLabel = term.termBytes[prefixLength] & 0xff;
                    }
                }
                else
                {
                    PendingBlock block = (PendingBlock)(ent);
                    if (!(block.prefix.length > prefixLength))
                        Debug.Fail("block.prefix.length>prefixLength");
                    suffixLeadLabel = block.prefix.bytes[block.prefix.offset + prefixLength] & 0xff;
                }

                if (suffixLeadLabel != lastSuffixLeadLabel)
                {
                    int itemsInBlock = i - nextBlockStart;
                    if (itemsInBlock >= this.pclass.minItemsInBlock && end - nextBlockStart > this.pclass.maxItemsInBlock)
                    {
                        // The count is too large for one block, so we must break it into "floor" blocks, where
                        // we record
                        // the leading label of the suffix of the first term in each floor block, so at search
                        // time we can
                        // jump to the right floor block.  We just use a naive greedy segmenter here: make a new
                        // floor
                        // block as soon as we have at least minItemsInBlock.  This is not always best: it often
                        // produces
                        // a too-small block as the final block:
                        bool isFloor = itemsInBlock < count;
                        newBlocks.Add(WriteBlock(prefixLength, isFloor, nextFloorLeadLabel, nextBlockStart, i, hasTerms, hasSubBlocks));
                        hasTerms = false;
                        hasSubBlocks = false;
                        nextFloorLeadLabel = suffixLeadLabel;
                        nextBlockStart = i;
                    }

                    lastSuffixLeadLabel = suffixLeadLabel;
                }

                if (ent.isTerm)
                {
                    hasTerms = true;
                }
                else
                {
                    hasSubBlocks = true;
                }
            }

            // Write last block, if any:
            if (nextBlockStart < end)
            {
                int itemsInBlock = end - nextBlockStart;
                bool isFloor = itemsInBlock < count;
                newBlocks.Add(WriteBlock(prefixLength, isFloor, nextFloorLeadLabel, nextBlockStart, end, hasTerms, hasSubBlocks));
            }

            if (!(newBlocks.IsEmpty() == false))
                Debug.Fail("newBlocks.IsEmpty()==false");
            PendingBlock firstBlock = newBlocks[0];
            if (!(firstBlock.isFloor || newBlocks.Count == 1))
                Debug.Fail("firstBlock.isFloor||newBlocks.Count==1");
            firstBlock.CompileIndex(newBlocks, this.pclass.scratchBytes, this.pclass.scratchIntsRef);
            // Remove slice from the top of the pending stack, that we just wrote:
            pending.SubList(pending.Count - count, pending.Count).Clear();
            // Append new block
            pending.Add(firstBlock);
            newBlocks.Clear();
        }

        private bool AllEqual(byte[] b, int startOffset, int endOffset, byte value)
        {
            Objects.CheckFromToIndex(startOffset, endOffset, b.Length);
            for (int i = startOffset; i < endOffset; ++i)
            {
                if (b[i] != value)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Writes the specified slice (start is inclusive, end is exclusive) from pending stack as a new
        /// block. If isFloor is true, there were too many (more than maxItemsInBlock) entries sharing
        /// the same prefix, and so we broke it into multiple floor blocks where we record the starting
        /// label of the suffix of each floor block.
        /// </summary>
        private PendingBlock WriteBlock(int prefixLength, bool isFloor, int floorLeadLabel, int start, int end, bool hasTerms, bool hasSubBlocks)
        {
            if (!(end > start))
                Debug.Fail("end>start");
            long startFP = this.pclass.termsOut.GetFilePointer();
            bool hasFloorLeadLabel = isFloor && floorLeadLabel != -1;
            BytesRef prefix = new BytesRef(prefixLength + (hasFloorLeadLabel ? 1 : 0));
            Array.Copy(lastTerm.Get().bytes, 0, prefix.bytes, 0, prefixLength);
            prefix.length = prefixLength;
            // if (DEBUG2) System.out.println("    writeBlock field=" + fieldInfo.name + " prefix=" +
            // ToStringUtils.bytesRefToString(prefix) + " fp=" + startFP + " isFloor=" + isFloor +
            // " isLastInFloor=" + (end == pending.size()) + " floorLeadLabel=" + floorLeadLabel +
            // " start=" + start + " end=" + end + " hasTerms=" + hasTerms + " hasSubBlocks=" +
            // hasSubBlocks);
            // Write block header:
            int numEntries = end - start;
            int code = numEntries << 1;
            if (end == pending.Count)
            {
                // Last block:
                code |= 1;
            }

            this.pclass.termsOut.WriteVInt(code);
            /*
             if (DEBUG) {
             System.out.println("  writeBlock " + (isFloor ? "(floor) " : "") + "seg=" + segment + " pending.size()=" +
             pending.size() + " prefixLength=" + prefixLength + " indexPrefix=" + ToStringUtils.bytesRefToString(prefix) +
             " entCount=" + (end-start+1) + " startFP=" + startFP + (isFloor ? (" floorLeadLabel=" + Integer.toHexString(floorLeadLabel)) : ""));
             }
             */
            // 1st pass: pack term suffix bytes into byte[] blob
            // TODO: cutover to bulk int codec... simple64?
            // We optimize the leaf block case (block has only terms), writing a more
            // compact format in this case:
            bool isLeafBlock = hasSubBlocks == false;
            IList<FST<BytesRef>> subIndices;
            bool absolute = true;
            if (isLeafBlock)
            {
                // Block contains only ordinary terms:
                subIndices = null;
                StatsWriter statsWriter = new StatsWriter(this.statsWriter, fieldInfo.GetIndexOptions() != IndexOptions.DOCS);
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (!(ent.isTerm))
                        Debug.Fail("i=" + i);
                    PendingTerm term = (PendingTerm)(ent);
                    if (!(StringHelper.StartsWith(term.termBytes, prefix)))
                        Debug.Fail(term + " prefix=" + prefix);
                    BlockTermState state = term.state;
                    int suffix = term.termBytes.Length - prefixLength;
                    // if (DEBUG2) {
                    //  BytesRef suffixBytes = new BytesRef(suffix);
                    //  System.arraycopy(term.termBytes, prefixLength, suffixBytes.bytes, 0, suffix);
                    //  suffixBytes.length = suffix;
                    //  System.out.println("    write term suffix=" +
                    // ToStringUtils.bytesRefToString(suffixBytes));
                    // }
                    // For leaf block we write suffix straight
                    suffixLengthsWriter.WriteVInt(suffix);
                    suffixWriter.Append(term.termBytes, prefixLength, suffix);
                    if (!(floorLeadLabel == -1 || (term.termBytes[prefixLength] & 0xff) >= floorLeadLabel))
                        Debug.Fail("floorLeadLabel==-1||(term.termBytes[prefixLength]&0xff)>=floorLeadLabel");
                    // Write term stats, to separate byte[] blob:
                    statsWriter.Add(state.docFreq, state.totalTermFreq);
                    this.pclass.// Write term meta data
                    postingsWriter.EncodeTerm(metaWriter, fieldInfo, state, absolute);
                    absolute = false;
                }

                statsWriter.Finish();
            }
            else
            {
                // Block has at least one prefix term or a sub block:
                subIndices = new List();
                StatsWriter statsWriter = new StatsWriter(this.statsWriter, fieldInfo.GetIndexOptions() != IndexOptions.DOCS);
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (ent.isTerm)
                    {
                        PendingTerm term = (PendingTerm)(ent);
                        if (!(StringHelper.StartsWith(term.termBytes, prefix)))
                            Debug.Fail(term + " prefix=" + prefix);
                        BlockTermState state = term.state;
                        int suffix = term.termBytes.Length - prefixLength;
                        suffixLengthsWriter.WriteVInt(suffix << 1);
                        suffixWriter.Append(term.termBytes, prefixLength, suffix);
                        // Write term stats, to separate byte[] blob:
                        statsWriter.Add(state.docFreq, state.totalTermFreq);
                        this.pclass.// TODO: now that terms dict "sees" these longs,
                        // we can explore better column-stride encodings
                        // to encode all long[0]s for this block at
                        // once, all long[1]s, etc., e.g. using
                        // Simple64.  Alternatively, we could interleave
                        // stats + meta ... no reason to have them
                        // separate anymore:
                        // Write term meta data
                        postingsWriter.EncodeTerm(metaWriter, fieldInfo, state, absolute);
                        absolute = false;
                    }
                    else
                    {
                        PendingBlock block = (PendingBlock)(ent);
                        if (!(StringHelper.StartsWith(block.prefix, prefix)))
                            Debug.Fail("StringHelper.StartsWith(block.prefix,prefix)");
                        int suffix = block.prefix.length - prefixLength;
                        if (!(StringHelper.StartsWith(block.prefix, prefix)))
                            Debug.Fail("StringHelper.StartsWith(block.prefix,prefix)");
                        if (!(suffix > 0))
                            Debug.Fail("suffix>0");
                        // For non-leaf block we borrow 1 bit to record
                        // if entry is term or sub-block:f
                        suffixLengthsWriter.WriteVInt((suffix << 1) | 1);
                        suffixWriter.Append(block.prefix.bytes, prefixLength, suffix);
                        if (!(floorLeadLabel == -1 || (block.prefix.bytes[prefixLength] & 0xff) >= floorLeadLabel))
                            Debug.Fail("floorLeadLabel=" + floorLeadLabel + " suffixLead=" + (block.prefix.bytes[prefixLength] & 0xff));
                        if (!(block.fp < startFP))
                            Debug.Fail("block.fp<startFP");
                        suffixLengthsWriter.WriteVLong(startFP - block.fp);
                        subIndices.Add(block.index);
                    }
                }

                statsWriter.Finish();
                if (!(subIndices.Count != 0))
                    Debug.Fail("subIndices.Count!=0");
            }

            // Write suffixes byte[] blob to terms dict output, either uncompressed, compressed with LZ4
            // or with LowercaseAsciiCompression.
            CompressionAlgorithm compressionAlg = CompressionAlgorithm.NO_COMPRESSION;
            // If there are 2 suffix bytes or less per term, then we don't bother compressing as suffix
            // are unlikely what
            // makes the terms dictionary large, and it also tends to be frequently the case for dense IDs
            // like
            // auto-increment IDs, so not compressing in that case helps not hurt ID lookups by too much.
            // We also only start compressing when the prefix length is greater than 2 since blocks whose
            // prefix length is
            // 1 or 2 always all get visited when running a fuzzy query whose max number of edits is 2.
            if (suffixWriter.Length() > 2L * numEntries && prefixLength > 2)
            {
                // LZ4 inserts references whenever it sees duplicate strings of 4 chars or more, so only try
                // it out if the
                // average suffix length is greater than 6.
                if (suffixWriter.Length() > 6L * numEntries)
                {
                    if (compressionHashTable == null)
                    {
                        compressionHashTable = new LZ4.HighCompressionHashTable();
                    }

                    LZ4.Compress(suffixWriter.Bytes(), 0, suffixWriter.Length(), spareWriter, compressionHashTable);
                    if (spareWriter.Count < suffixWriter.Length() - (suffixWriter.Length() >>> 2))
                    {
                        // LZ4 saved more than 25%, go for it
                        compressionAlg = CompressionAlgorithm.LZ4;
                    }
                }

                if (compressionAlg == CompressionAlgorithm.NO_COMPRESSION)
                {
                    spareWriter.Reset();
                    if (spareBytes.Length < suffixWriter.Length())
                    {
                        spareBytes = new byte[ArrayUtil.Oversize(suffixWriter.Length(), 1)];
                    }

                    if (LowercaseAsciiCompression.Compress(suffixWriter.Bytes(), suffixWriter.Length(), spareBytes, spareWriter))
                    {
                        compressionAlg = CompressionAlgorithm.LOWERCASE_ASCII;
                    }
                }
            }

            long token = ((long)(suffixWriter.Length())) << 3;
            if (isLeafBlock)
            {
                token |= 0x04;
            }

            token |= compressionAlg.code;
            this.pclass.termsOut.WriteVLong(token);
            if (compressionAlg == CompressionAlgorithm.NO_COMPRESSION)
            {
                this.pclass.termsOut.WriteBytes(suffixWriter.Bytes(), suffixWriter.Length());
            }
            else
            {
                spareWriter.CopyTo(this.pclass.termsOut);
            }

            suffixWriter.SetLength(0);
            spareWriter.Reset();
            // Write suffix lengths
            int numSuffixBytes = Math.ToIntExact(suffixLengthsWriter.Count);
            spareBytes = ArrayUtil.GrowNoCopy(spareBytes, numSuffixBytes);
            suffixLengthsWriter.CopyTo(new ByteArrayDataOutput(spareBytes));
            suffixLengthsWriter.Reset();
            if (AllEqual(spareBytes, 1, numSuffixBytes, spareBytes[0]))
            {
                this.pclass.// Structured fields like IDs often have most values of the same length
                termsOut.WriteVInt((numSuffixBytes << 1) | 1);
                this.pclass.termsOut.WriteByte(spareBytes[0]);
            }
            else
            {
                this.pclass.termsOut.WriteVInt(numSuffixBytes << 1);
                this.pclass.termsOut.WriteBytes(spareBytes, numSuffixBytes);
            }

            // Stats
            int numStatsBytes = Math.ToIntExact(statsWriter.Count);
            this.pclass.termsOut.WriteVInt(numStatsBytes);
            statsWriter.CopyTo(this.pclass.termsOut);
            statsWriter.Reset();
            this.pclass.// Write term meta data byte[] blob
            termsOut.WriteVInt((int)(metaWriter.Count));
            metaWriter.CopyTo(this.pclass.termsOut);
            metaWriter.Reset();
            if (hasFloorLeadLabel)
            {
                // We already allocated to length+1 above:
                prefix.bytes[prefix.length++] = (byte)(floorLeadLabel);
            }

            return new PendingBlock(prefix, startFP, hasTerms, isFloor, floorLeadLabel, subIndices);
        }

        internal TermsWriter(FieldInfo fieldInfo)
        {
            this.fieldInfo = fieldInfo;
            if (!(fieldInfo.GetIndexOptions() != IndexOptions.NONE))
                Debug.Fail("fieldInfo.GetIndexOptions()!=IndexOptions.NONE");
            docsSeen = new FixedBitSet(this.pclass.maxDoc);
            this.pclass.postingsWriter.SetField(fieldInfo);
        }

        /// <summary>
        /// Writes one term's worth of postings.
        /// </summary>
        public virtual void Write(BytesRef text, Org.Apache.Lucene.Index.TermsEnum termsEnum, NormsProducer norms)
        {
            BlockTermState state = this.pclass.postingsWriter.WriteTerm(text, termsEnum, docsSeen, norms);
            if (state != null)
            {
                if (!(state.docFreq != 0))
                    Debug.Fail("state.docFreq!=0");
                if (!(fieldInfo.GetIndexOptions() == IndexOptions.DOCS || state.totalTermFreq >= state.docFreq))
                    Debug.Fail("postingsWriter=" + this.pclass.postingsWriter);
                PushTerm(text);
                PendingTerm term = new PendingTerm(text, state);
                pending.Add(term);
                sumDocFreq += state.docFreq;
                sumTotalTermFreq += state.totalTermFreq;
                numTerms++;
                if (firstPendingTerm == null)
                {
                    firstPendingTerm = term;
                }

                lastPendingTerm = term;
            }
        }

        /// <summary>
        /// Pushes the new term to the top of the stack, and writes new blocks.
        /// </summary>
        private void PushTerm(BytesRef text)
        {
            // Find common prefix between last term and current term:
            int prefixLength = DummyArrays.Mismatch(lastTerm.Bytes(), 0, lastTerm.Length(), text.bytes, text.offset, text.offset + text.length);
            if (prefixLength == -1)
            {
                // Only happens for the first term, if it is empty
                if (!(lastTerm.Length() == 0))
                    Debug.Fail("lastTerm.Length()==0");
                prefixLength = 0;
            }

            // if (DEBUG) System.out.println("  shared=" + pos + "  lastTerm.length=" + lastTerm.length);
            // Close the "abandoned" suffix now:
            for (int i = lastTerm.Length() - 1; i >= prefixLength; i--)
            {
                // How many items on top of the stack share the current suffix
                // we are closing:
                int prefixTopSize = pending.Count - prefixStarts[i];
                if (prefixTopSize >= this.pclass.minItemsInBlock)
                {
                    // if (DEBUG) System.out.println("pushTerm i=" + i + " prefixTopSize=" + prefixTopSize +
                    // " minItemsInBlock=" + minItemsInBlock);
                    WriteBlocks(i + 1, prefixTopSize);
                    prefixStarts[i] -= prefixTopSize - 1;
                }
            }

            if (prefixStarts.Length < text.length)
            {
                prefixStarts = ArrayUtil.Grow(prefixStarts, text.length);
            }

            // Init new tail:
            for (int i = prefixLength; i < text.length; i++)
            {
                prefixStarts[i] = pending.Count;
            }

            lastTerm.CopyBytes(text);
        }

        // Finishes all terms in this field
        public virtual void Finish()
        {
            if (numTerms > 0)
            {
                // if (DEBUG) System.out.println("BTTW: finish prefixStarts=" +
                // DummyArrays.toString(prefixStarts));
                // Add empty term to force closing of all final blocks:
                PushTerm(new BytesRef());
                // TODO: if pending.size() is already 1 with a non-zero prefix length
                // we can save writing a "degenerate" root block, but we have to
                // fix all the places that assume the root block's prefix is the empty string:
                PushTerm(new BytesRef());
                WriteBlocks(0, pending.Count);
                // We better have one final "root" block:
                if (!(pending.Count == 1 && !pending[0].isTerm))
                    Debug.Fail("pending.size()=" + pending.Count + " pending=" + pending);
                PendingBlock root = (PendingBlock)(pending[0]);
                if (!(root.prefix.length == 0))
                    Debug.Fail("root.prefix.length==0");
                BytesRef rootCode = root.index.GetEmptyOutput();
                if (!(rootCode != null))
                    Debug.Fail("rootCode!=null");
                ByteBuffersDataOutput metaOut = new ByteBuffersDataOutput();
                this.pclass.fields.Add(metaOut);
                metaOut.WriteVInt(fieldInfo.number);
                metaOut.WriteVLong(numTerms);
                metaOut.WriteVInt(rootCode.length);
                metaOut.WriteBytes(rootCode.bytes, rootCode.offset, rootCode.length);
                if (!(fieldInfo.GetIndexOptions() != IndexOptions.NONE))
                    Debug.Fail("fieldInfo.GetIndexOptions()!=IndexOptions.NONE");
                if (fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                {
                    metaOut.WriteVLong(sumTotalTermFreq);
                }

                metaOut.WriteVLong(sumDocFreq);
                metaOut.WriteVInt(docsSeen.Cardinality());
                WriteBytesRef(metaOut, new BytesRef(firstPendingTerm.termBytes));
                WriteBytesRef(metaOut, new BytesRef(lastPendingTerm.termBytes));
                metaOut.WriteVLong(this.pclass.indexOut.GetFilePointer());
                // Write FST to index
                root.index.Save(metaOut, this.pclass.indexOut); // System.out.println("  write FST " + indexStartFP + " field=" + fieldInfo.name);
            /*
        if (DEBUG) {
          final String dotFileName = segment + "_" + fieldInfo.name + ".dot";
          Writer w = new OutputStreamWriter(new FileOutputStream(dotFileName));
          Util.toDot(root.index, w, false, false);
          System.out.println("SAVED to " + dotFileName);
          w.close();
        }
        */
            }
            else
            {
                if (!(sumTotalTermFreq == 0 || fieldInfo.GetIndexOptions() == IndexOptions.DOCS && sumTotalTermFreq == -1))
                    Debug.Fail("sumTotalTermFreq==0||fieldInfo.GetIndexOptions()==IndexOptions.DOCS&&sumTotalTermFreq==-1");
                if (!(sumDocFreq == 0))
                    Debug.Fail("sumDocFreq==0");
                if (!(docsSeen.Cardinality() == 0))
                    Debug.Fail("docsSeen.Cardinality()==0");
            }
        }

        private readonly ByteBuffersDataOutput suffixLengthsWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly BytesRefBuilder suffixWriter = new BytesRefBuilder();
        private readonly ByteBuffersDataOutput statsWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput metaWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput spareWriter = ByteBuffersDataOutput.NewResettableInstance();
        private byte[] spareBytes = BytesRef.EMPTY_BYTES;
        private LZ4.HighCompressionHashTable compressionHashTable;
    }

    private bool closed;
    public override void Dispose()
    {
        if (closed)
        {
            return;
        }

        closed = true;
        bool success = false;
        try
        {
            metaOut.WriteVInt(fields.Count);
            foreach (ByteBuffersDataOutput fieldMeta in fields)
            {
                fieldMeta.CopyTo(metaOut);
            }

            CodecUtil.WriteFooter(indexOut);
            metaOut.WriteLong(indexOut.GetFilePointer());
            CodecUtil.WriteFooter(termsOut);
            metaOut.WriteLong(termsOut.GetFilePointer());
            CodecUtil.WriteFooter(metaOut);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(metaOut, termsOut, indexOut, postingsWriter);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(metaOut, termsOut, indexOut, postingsWriter);
            }
        }
    }

    private static void WriteBytesRef(Org.Apache.Lucene.Store.DataOutput @out, BytesRef bytes)
    {
        @out.WriteVInt(bytes.length);
        @out.WriteBytes(bytes.bytes, bytes.offset, bytes.length);
    }
}
