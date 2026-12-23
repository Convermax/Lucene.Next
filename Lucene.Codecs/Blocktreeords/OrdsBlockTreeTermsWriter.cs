using Lucene.Codecs;
using static Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
// javadocs
using Lucene.Codecs.Lucene103.Blocktree;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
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

namespace Lucene.Codecs.Blocktreeords;
public sealed class OrdsBlockTreeTermsWriter : FieldsConsumer
{
    internal static readonly FSTOrdsOutputs FST_OUTPUTS = new FSTOrdsOutputs();
    internal static readonly Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output NO_OUTPUT = FST_OUTPUTS.GetNoOutput();
    /// <summary>
    /// Suggested default value for the {@code minItemsInBlock} parameter to {@link
    /// #OrdsBlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)}.
    /// </summary>
    public static readonly int DEFAULT_MIN_BLOCK_SIZE = 25;
    /// <summary>
    /// Suggested default value for the {@code maxItemsInBlock} parameter to {@link
    /// #OrdsBlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)}.
    /// </summary>
    public static readonly int DEFAULT_MAX_BLOCK_SIZE = 48;
    internal static readonly int OUTPUT_FLAGS_NUM_BITS = 2;
    internal static readonly int OUTPUT_FLAGS_MASK = 0x3;
    internal static readonly int OUTPUT_FLAG_IS_FLOOR = 0x1;
    internal static readonly int OUTPUT_FLAG_HAS_TERMS = 0x2;
    /// <summary>
    /// Extension of terms file
    /// </summary>
    internal static readonly string TERMS_EXTENSION = "tio";
    internal static readonly string TERMS_CODEC_NAME = "OrdsBlockTreeTerms";
    /// <summary>
    /// Initial terms format.
    /// </summary>
    public static readonly int VERSION_START = 1;
    /// <summary>
    /// Current terms format.
    /// </summary>
    public static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Extension of terms index file
    /// </summary>
    internal static readonly string TERMS_INDEX_EXTENSION = "tipo";
    internal static readonly string TERMS_INDEX_CODEC_NAME = "OrdsBlockTreeIndex";
    private readonly Lucene.Store.IndexOutput @out;
    private readonly Lucene.Store.IndexOutput indexOut;
    internal readonly int maxDoc;
    internal readonly int minItemsInBlock;
    internal readonly int maxItemsInBlock;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    private record FieldMetaData(FieldInfo fieldInfo, Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output rootCode, long numTerms, long indexStartFP, long sumTotalTermFreq, long sumDocFreq, int docCount, BytesRef minTerm, BytesRef maxTerm): ValidatedRecord
    {
        protected override void Validate()
        {
            if (Asserts.Enabled && !(numTerms > 0))
                throw new InvalidOperationException("numTerms>0");
            if (Asserts.Enabled && !(rootCode != null))
                throw new InvalidOperationException("field=" + fieldInfo.name + " numTerms=" + numTerms);
        }
    }

    private readonly IList<FieldMetaData> fields = new List<FieldMetaData>();
    // private final String segment;
    /// <summary>
    /// Create a new writer. The number of items (terms or sub-blocks) per block will aim to be between
    /// minItemsPerBlock and maxItemsPerBlock, though in some cases the blocks may be smaller than the
    /// min.
    /// </summary>
    public OrdsBlockTreeTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter, int minItemsInBlock, int maxItemsInBlock)
    {
        Lucene103BlockTreeTermsWriter.ValidateSettings(minItemsInBlock, maxItemsInBlock);
        maxDoc = state.segmentInfo.MaxDoc();
        string termsFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_EXTENSION);
        @out = state.directory.CreateOutput(termsFileName, state.context);
        Lucene.Store.IndexOutput indexOut = null;
        try
        {
            fieldInfos = state.fieldInfos;
            this.minItemsInBlock = minItemsInBlock;
            this.maxItemsInBlock = maxItemsInBlock;
            CodecUtil.WriteIndexHeader(@out, TERMS_CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string termsIndexFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_INDEX_EXTENSION);
            indexOut = state.directory.CreateOutput(termsIndexFileName, state.context);
            CodecUtil.WriteIndexHeader(indexOut, TERMS_INDEX_CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            this.postingsWriter = postingsWriter;
            // segment = state.segmentInfo.name;
            // System.out.println("BTW.init seg=" + state.segmentName);
            // have consumer write its format/header
            postingsWriter.Init(@out, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out, indexOut);
            throw;
        }

        this.indexOut = indexOut;
    }

    public override void Write(Fields fields, NormsProducer norms)
    {
        string lastField = null;
        foreach (string field in fields)
        {
            if (Asserts.Enabled && !(lastField == null || string.CompareOrdinal(lastField, field) < 0))
                throw new InvalidOperationException("lastField==null||lastField.CompareTo(field)<0");
            lastField = field;
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                continue;
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = new TermsWriter(fieldInfos.FieldInfo(field), this);
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                termsWriter.Write(term, termsEnum, norms);
            }

            termsWriter.Finish();
        }
    }

    internal static long EncodeOutput(long fp, bool hasTerms, bool isFloor)
    {
        if (Asserts.Enabled && !(fp < (1L << 62)))
            throw new InvalidOperationException("fp<(1L<<62)");
        return (fp << 2) | (hasTerms ? OUTPUT_FLAG_HAS_TERMS : 0L) | (isFloor ? OUTPUT_FLAG_IS_FLOOR : 0L);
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
            this.termBytes = ArrayUtil.CopyOfSubArray(term.bytes, term.offset, term.offset + term.length);
            this.state = state;
        }

        public override string ToString()
        {
            return ToStringUtils.BytesRefToString(termBytes);
        }
    }

    private record SubIndex(FST<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> index, long termOrdStart)
    {
    }

    private sealed class PendingBlock : PendingEntry
    {
        public readonly BytesRef prefix;
        public readonly long fp;
        public FST<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> index;
        public IList<SubIndex> subIndices;
        public readonly bool hasTerms;
        public readonly bool isFloor;
        public readonly int floorLeadByte;
        public long totFloorTermCount;
        private readonly long totalTermCount;
        public PendingBlock(BytesRef prefix, long fp, bool hasTerms, long totalTermCount, bool isFloor, int floorLeadByte, IList<SubIndex> subIndices) : base(false)
        {
            this.prefix = prefix;
            this.fp = fp;
            this.hasTerms = hasTerms;
            this.totalTermCount = totalTermCount;
            if (Asserts.Enabled && !(totalTermCount > 0))
                throw new InvalidOperationException("totalTermCount>0");
            this.isFloor = isFloor;
            this.floorLeadByte = floorLeadByte;
            this.subIndices = subIndices;
        }

        public override string ToString()
        {
            return "BLOCK: " + ToStringUtils.BytesRefToString(prefix);
        }

        public void CompileIndex(IList<PendingBlock> blocks, ByteBuffersDataOutput scratchBytes, IntsRefBuilder scratchIntsRef)
        {
            if (Asserts.Enabled && !((isFloor && blocks.Count > 1) || (isFloor == false && blocks.Count == 1)))
                throw new InvalidOperationException("isFloor=" + isFloor + " blocks=" + blocks);
            if (Asserts.Enabled && !(this == blocks[0]))
                throw new InvalidOperationException("this==blocks[0]");
            if (Asserts.Enabled && !(scratchBytes.Size() == 0))
                throw new InvalidOperationException("scratchBytes.Count==0");
            // TODO: try writing the leading vLong in MSB order
            // (opposite of what Lucene does today), for better
            // outputs sharing in the FST
            long lastSumTotalTermCount = 0;
            long sumTotalTermCount = totalTermCount;
            scratchBytes.WriteVLong(EncodeOutput(fp, hasTerms, isFloor));
            if (isFloor)
            {
                scratchBytes.WriteVInt(blocks.Count - 1);
                for (int i = 1; i < blocks.Count; i++)
                {
                    PendingBlock sub = blocks[i];
                    if (Asserts.Enabled && !(sub.floorLeadByte != -1))
                        throw new InvalidOperationException("sub.floorLeadByte!=-1");
                    // if (DEBUG) {
                    //  System.out.println("    write floorLeadByte=" +
                    // Integer.toHexString(sub.floorLeadByte&0xff));
                    // }
                    scratchBytes.WriteByte((byte)(sub.floorLeadByte));
                    // System.out.println("  write floor byte=" + (byte) sub.floorLeadByte + " ordShift=" +
                    // sumTotalTermCount);
                    scratchBytes.WriteVLong(sumTotalTermCount - lastSumTotalTermCount);
                    lastSumTotalTermCount = sumTotalTermCount;
                    sumTotalTermCount += sub.totalTermCount;
                    if (Asserts.Enabled && !(sub.fp > fp))
                        throw new InvalidOperationException("sub.fp>fp");
                    scratchBytes.WriteVLong((sub.fp - fp) << 1 | (sub.hasTerms ? 1 : 0));
                }
            }

            FSTCompiler<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> fstCompiler = new FSTCompiler.Builder<Output>(FST.INPUT_TYPE.BYTE1, FST_OUTPUTS).Build();
            // if (DEBUG) {
            //  System.out.println("  compile index for prefix=" + prefix);
            // }
            // indexBuilder.DEBUG = false;
            byte[] bytes = scratchBytes.ToArrayCopy();
            if (Asserts.Enabled && !(bytes.Length > 0))
                throw new InvalidOperationException("bytes.length>0");
            fstCompiler.Add(Util.Fst.Util.ToIntsRef(prefix, scratchIntsRef), FST_OUTPUTS.NewOutput(new BytesRef(bytes, 0, bytes.Length), 0, long.MaxValue - (sumTotalTermCount - 1)));
            scratchBytes.Reset();
            long termOrdOffset = 0;
            foreach (PendingBlock block in blocks)
            {
                if (block.subIndices != null)
                {
                    foreach (SubIndex subIndex in block.subIndices)
                    {
                        Append(fstCompiler, subIndex.index, termOrdOffset + subIndex.termOrdStart, scratchIntsRef);
                    }

                    block.subIndices = null;
                }

                termOrdOffset += block.totalTermCount;
            }

            totFloorTermCount = termOrdOffset;
            if (Asserts.Enabled && !(sumTotalTermCount == totFloorTermCount))
                throw new InvalidOperationException("sumTotalTermCount==totFloorTermCount");
            index = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
            if (Asserts.Enabled && !(subIndices == null))
                throw new InvalidOperationException("subIndices==null"); /*
      Writer w = new OutputStreamWriter(new FileOutputStream("out.dot"));
      Util.toDot(index, w, false, false);
      System.out.println("SAVED to out.dot");
      w.close();
      */
        }

        // TODO: maybe we could add bulk-add method to
        // Builder?  Takes FST and unions it w/ current
        // FST.
        private void Append(FSTCompiler<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> fstCompiler, FST<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> subIndex, long termOrdOffset, IntsRefBuilder scratchIntsRef)
        {
            BytesRefFSTEnum<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> subIndexEnum = new BytesRefFSTEnum<Output>(subIndex);
            BytesRefFSTEnum<Output>.InputOutput<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> indexEnt;
            while ((indexEnt = subIndexEnum.Next()) != null)
            {
                // if (DEBUG) {
                //  System.out.println("      add sub=" + indexEnt.input + " " + indexEnt.input + " output="
                // + indexEnt.output);
                // }
                Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = indexEnt.output;
                // long blockTermCount = output.endOrd - output.startOrd + 1;
                Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output newOutput = FST_OUTPUTS.NewOutput(output.bytes, termOrdOffset + output.startOrd, output.endOrd - termOrdOffset);
                // System.out.println("  append sub=" + indexEnt.input + " output=" + indexEnt.output +
                // " termOrdOffset=" + termOrdOffset + " blockTermCount=" + blockTermCount  + " newOutput="
                // + newOutput  + " endOrd=" + (termOrdOffset+long.MaxValue-output.endOrd));
                fstCompiler.Add(Util.Fst.Util.ToIntsRef(indexEnt.input, scratchIntsRef), newOutput);
            }
        }
    }

    private readonly ByteBuffersDataOutput scratchBytes = ByteBuffersDataOutput.NewResettableInstance();
    private readonly IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
    internal class TermsWriter
    {
        private readonly FieldInfo fieldInfo;
        private long numTerms;
        internal readonly FixedBitSet docsSeen;
        internal long sumTotalTermFreq;
        internal long sumDocFreq;
        internal long indexStartFP;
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
        private readonly IList<PendingEntry> pending = new List<PendingEntry>();
        // Reused in writeBlocks:
        private readonly IList<PendingBlock> newBlocks = new List<PendingBlock>();
        private PendingTerm firstPendingTerm;
        private PendingTerm lastPendingTerm;
        /// <summary>
        /// Writes the top count entries in pending, using prevTerm to compute the prefix.
        /// </summary>
        internal virtual void WriteBlocks(int prefixLength, int count)
        {
            if (Asserts.Enabled && !(count > 0))
                throw new InvalidOperationException("count>0");
            /*
             if (DEBUG) {
             BytesRef br = new BytesRef(lastTerm.bytes);
             br.offset = lastTerm.offset;
             br.length = prefixLength;
             System.out.println("writeBlocks: " + br.utf8ToString() + " count=" + count);
             }
             */
            // Root block better write all remaining pending entries:
            if (Asserts.Enabled && !(prefixLength > 0 || count == pending.Count))
                throw new InvalidOperationException("prefixLength>0||count==pending.Count");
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
                        if (Asserts.Enabled && !(lastSuffixLeadLabel == -1))
                            throw new InvalidOperationException("lastSuffixLeadLabel==-1");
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
                    if (Asserts.Enabled && !(block.prefix.length > prefixLength))
                        throw new InvalidOperationException("block.prefix.length>prefixLength");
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

            if (Asserts.Enabled && !(newBlocks.IsEmpty() == false))
                throw new InvalidOperationException("newBlocks.IsEmpty()==false");
            PendingBlock firstBlock = newBlocks[0];
            if (Asserts.Enabled && !(firstBlock.isFloor || newBlocks.Count == 1))
                throw new InvalidOperationException("firstBlock.isFloor||newBlocks.Count==1");
            firstBlock.CompileIndex(newBlocks, this.pclass.scratchBytes, this.pclass.scratchIntsRef);
            // Remove slice from the top of the pending stack, that we just wrote:
            pending.SubList(pending.Count - count, pending.Count).Clear();
            // Append new block
            pending.Add(firstBlock);
            newBlocks.Clear();
        }

        /// <summary>
        /// Writes the specified slice (start is inclusive, end is exclusive) from pending stack as a new
        /// block. If isFloor is true, there were too many (more than maxItemsInBlock) entries sharing
        /// the same prefix, and so we broke it into multiple floor blocks where we record the starting
        /// label of the suffix of each floor block.
        /// </summary>
        private PendingBlock WriteBlock(int prefixLength, bool isFloor, int floorLeadLabel, int start, int end, bool hasTerms, bool hasSubBlocks)
        {
            if (Asserts.Enabled && !(end > start))
                throw new InvalidOperationException("end>start");
            long startFP = this.pclass.@out.GetFilePointer();
            bool hasFloorLeadLabel = isFloor && floorLeadLabel != -1;
            BytesRef prefix = new BytesRef(prefixLength + (hasFloorLeadLabel ? 1 : 0));
            Array.Copy(lastTerm.Bytes(), 0, prefix.bytes, 0, prefixLength);
            prefix.length = prefixLength;
            // Write block header:
            int numEntries = end - start;
            int code = numEntries << 1;
            if (end == pending.Count)
            {
                // Last block:
                code |= 1;
            }

            this.pclass.@out.WriteVInt(code);
            IList<SubIndex> subIndices;
            // We optimize the leaf block case (block has only terms), writing a more
            // compact format in this case:
            bool isLeafBlock = hasSubBlocks == false;
            // Number of terms in this block and all sub-blocks (recursively)
            long totalTermCount;
            bool absolute = true;
            if (isLeafBlock)
            {
                // Only terms:
                subIndices = null;
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (Asserts.Enabled && !(ent.isTerm))
                        throw new InvalidOperationException("i=" + i);
                    PendingTerm term = (PendingTerm)(ent);
                    if (Asserts.Enabled && !(StringHelper.StartsWith(term.termBytes, prefix)))
                        throw new InvalidOperationException(term + " prefix=" + prefix);
                    BlockTermState state = term.state;
                    int suffix = term.termBytes.Length - prefixLength;
                    /*
                     if (DEBUG) {
                     BytesRef suffixBytes = new BytesRef(suffix);
                     System.arraycopy(term.term.bytes, prefixLength, suffixBytes.bytes, 0, suffix);
                     suffixBytes.length = suffix;
                     System.out.println("    write term suffix=" + suffixBytes);
                     }
                     */
                    // For leaf block we write suffix straight
                    suffixWriter.WriteVInt(suffix);
                    suffixWriter.WriteBytes(term.termBytes, prefixLength, suffix);
                    if (Asserts.Enabled && !(floorLeadLabel == -1 || (term.termBytes[prefixLength] & 0xff) >= floorLeadLabel))
                        throw new InvalidOperationException("floorLeadLabel==-1||(term.termBytes[prefixLength]&0xff)>=floorLeadLabel");
                    // Write term stats, to separate byte[] blob:
                    statsWriter.WriteVInt(state.docFreq);
                    if (fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                    {
                        if (Asserts.Enabled && !(state.totalTermFreq >= state.docFreq))
                            throw new InvalidOperationException(state.totalTermFreq + " vs " + state.docFreq);
                        statsWriter.WriteVLong(state.totalTermFreq - state.docFreq);
                    }

                    this.pclass.// Write term meta data
                    postingsWriter.EncodeTerm(metaWriter, fieldInfo, state, absolute);
                    absolute = false;
                }

                totalTermCount = end - start;
            }
            else
            {
                // Mixed terms and sub-blocks:
                subIndices = new List<SubIndex>();
                totalTermCount = 0;
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (ent.isTerm)
                    {
                        PendingTerm term = (PendingTerm)(ent);
                        if (Asserts.Enabled && !(StringHelper.StartsWith(term.termBytes, prefix)))
                            throw new InvalidOperationException(term + " prefix=" + prefix);
                        BlockTermState state = term.state;
                        int suffix = term.termBytes.Length - prefixLength;
                        /*
                         if (DEBUG) {
                         BytesRef suffixBytes = new BytesRef(suffix);
                         System.arraycopy(term.term.bytes, prefixLength, suffixBytes.bytes, 0, suffix);
                         suffixBytes.length = suffix;
                         System.out.println("    write term suffix=" + suffixBytes);
                         }
                         */
                        // For non-leaf block we borrow 1 bit to record
                        // if entry is term or sub-block
                        suffixWriter.WriteVInt(suffix << 1);
                        suffixWriter.WriteBytes(term.termBytes, prefixLength, suffix);
                        if (Asserts.Enabled && !(floorLeadLabel == -1 || (term.termBytes[prefixLength] & 0xff) >= floorLeadLabel))
                            throw new InvalidOperationException("floorLeadLabel==-1||(term.termBytes[prefixLength]&0xff)>=floorLeadLabel");
                        // Write term stats, to separate byte[] blob:
                        statsWriter.WriteVInt(state.docFreq);
                        if (fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                        {
                            if (Asserts.Enabled && !(state.totalTermFreq >= state.docFreq))
                                throw new InvalidOperationException("state.totalTermFreq>=state.docFreq");
                            statsWriter.WriteVLong(state.totalTermFreq - state.docFreq);
                        }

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
                        totalTermCount++;
                    }
                    else
                    {
                        PendingBlock block = (PendingBlock)(ent);
                        if (Asserts.Enabled && !(StringHelper.StartsWith(block.prefix, prefix)))
                            throw new InvalidOperationException("StringHelper.StartsWith(block.prefix,prefix)");
                        int suffix = block.prefix.length - prefixLength;
                        if (Asserts.Enabled && !(suffix > 0))
                            throw new InvalidOperationException("suffix>0");
                        // For non-leaf block we borrow 1 bit to record
                        // if entry is term or sub-block
                        suffixWriter.WriteVInt((suffix << 1) | 1);
                        suffixWriter.WriteBytes(block.prefix.bytes, prefixLength, suffix);
                        if (Asserts.Enabled && !(floorLeadLabel == -1 || (block.prefix.bytes[prefixLength] & 0xff) >= floorLeadLabel))
                            throw new InvalidOperationException("floorLeadLabel==-1||(block.prefix.bytes[prefixLength]&0xff)>=floorLeadLabel");
                        if (Asserts.Enabled && !(block.fp < startFP))
                            throw new InvalidOperationException("block.fp<startFP");
                        suffixWriter.WriteVLong(startFP - block.fp);
                        suffixWriter.WriteVLong(block.totFloorTermCount);
                        subIndices.Add(new SubIndex(block.index, totalTermCount));
                        totalTermCount += block.totFloorTermCount;
                    }
                }

                if (Asserts.Enabled && !(subIndices.Count != 0))
                    throw new InvalidOperationException("subIndices.Count!=0");
            }

            this.pclass.// TODO: we could block-write the term suffix pointers;
            // this would take more space but would enable binary
            // search on lookup
            // Write suffixes byte[] blob to terms dict output:
            @out.WriteVInt((int)((suffixWriter.Size() << 1)) | (isLeafBlock ? 1 : 0));
            suffixWriter.CopyTo(this.pclass.@out);
            suffixWriter.Reset();
            this.pclass.// Write term stats byte[] blob
            @out.WriteVInt((int)(statsWriter.Size()));
            statsWriter.CopyTo(this.pclass.@out);
            statsWriter.Reset();
            this.pclass.// Write term meta data byte[] blob
            @out.WriteVInt((int)(metaWriter.Size()));
            metaWriter.CopyTo(this.pclass.@out);
            metaWriter.Reset();
            if (hasFloorLeadLabel)
            {
                // We already allocated to length+1 above:
                prefix.bytes[prefix.length++] = (byte)(floorLeadLabel);
            }

            return new PendingBlock(prefix, startFP, hasTerms, totalTermCount, isFloor, floorLeadLabel, subIndices);
        }

        internal TermsWriter(FieldInfo fieldInfo, OrdsBlockTreeTermsWriter pclass)
        {
            this.pclass = pclass;
            this.fieldInfo = fieldInfo;
            docsSeen = new FixedBitSet(this.pclass.maxDoc);
            this.pclass.postingsWriter.SetField(fieldInfo);
        }

        /// <summary>
        /// Writes one term's worth of postings.
        /// </summary>
        public virtual void Write(BytesRef text, Lucene.Index.TermsEnum termsEnum, NormsProducer norms)
        {
            BlockTermState state = this.pclass.postingsWriter.WriteTerm(text, termsEnum, docsSeen, norms);
            if (state != null)
            {
                if (Asserts.Enabled && !(state.docFreq != 0))
                    throw new InvalidOperationException("state.docFreq!=0");
                if (Asserts.Enabled && !(fieldInfo.GetIndexOptions() == IndexOptions.DOCS || state.totalTermFreq >= state.docFreq))
                    throw new InvalidOperationException("postingsWriter=" + this.pclass.postingsWriter);
                sumDocFreq += state.docFreq;
                sumTotalTermFreq += state.totalTermFreq;
                PushTerm(text);
                PendingTerm term = new PendingTerm(BytesRef.DeepCopyOf(text), state);
                pending.Add(term);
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
            int limit = Math.Min(lastTerm.Length(), text.length);
            // Find common prefix between last term and current term:
            int pos = 0;
            while (pos < limit && lastTerm.ByteAt(pos) == text.bytes[text.offset + pos])
            {
                pos++;
            }

            // if (DEBUG) System.out.println("  shared=" + pos + "  lastTerm.length=" + lastTerm.length);
            // Close the "abandoned" suffix now:
            for (int i = lastTerm.Length() - 1; i >= pos; i--)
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
            for (int i = pos; i < text.length; i++)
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
                // if (DEBUG) System.out.println("BTTW.finish pending.size()=" + pending.size());
                // TODO: if pending.size() is already 1 with a non-zero prefix length
                // we can save writing a "degenerate" root block, but we have to
                // fix all the places that assume the root block's prefix is the empty string:
                WriteBlocks(0, pending.Count);
                // We better have one final "root" block:
                if (Asserts.Enabled && !(pending.Count == 1 && !pending[0].isTerm))
                    throw new InvalidOperationException("pending.size()=" + pending.Count + " pending=" + pending);
                PendingBlock root = (PendingBlock)(pending[0]);
                if (Asserts.Enabled && !(root.prefix.length == 0))
                    throw new InvalidOperationException("root.prefix.length==0");
                if (Asserts.Enabled && !(root.index.GetEmptyOutput() != null))
                    throw new InvalidOperationException("root.index.GetEmptyOutput()!=null");
                // Write FST to index
                indexStartFP = this.pclass.indexOut.GetFilePointer();
                root.index.Save(this.pclass.indexOut, this.pclass.indexOut);
                if (Asserts.Enabled && !(firstPendingTerm != null))
                    throw new InvalidOperationException("firstPendingTerm!=null");
                BytesRef minTerm = new BytesRef(firstPendingTerm.termBytes);
                if (Asserts.Enabled && !(lastPendingTerm != null))
                    throw new InvalidOperationException("lastPendingTerm!=null");
                BytesRef maxTerm = new BytesRef(lastPendingTerm.termBytes);
                this.pclass.fields.Add(new FieldMetaData(fieldInfo, ((PendingBlock)(pending[0])).index.GetEmptyOutput(), numTerms, indexStartFP, sumTotalTermFreq, sumDocFreq, docsSeen.Cardinality(), minTerm, maxTerm));
            }
            else
            {
                if (Asserts.Enabled && !(docsSeen.Cardinality() == 0))
                    throw new InvalidOperationException("docsSeen.Cardinality()==0");
            }
        }

        private readonly ByteBuffersDataOutput suffixWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput statsWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput metaWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly OrdsBlockTreeTermsWriter pclass;
    }

    private bool closed;
    public override void Dispose()
    {
        if (closed)
        {
            return;
        }

        closed = true;
        using (@out)
        using (indexOut)
        using (postingsWriter)
        {
            long dirStart = @out.GetFilePointer();
            long indexDirStart = indexOut.GetFilePointer();
            @out.WriteVInt(fields.Count);
            foreach (FieldMetaData field in fields)
            {
                // System.out.println("  field " + field.fieldInfo.name + " " + field.numTerms + " terms
                // longsSize=" + field.longsSize);
                @out.WriteVInt(field.fieldInfo.number);
                if (Asserts.Enabled && !(field.numTerms > 0))
                    throw new InvalidOperationException("field.numTerms>0");
                @out.WriteVLong(field.numTerms);
                @out.WriteVInt(field.rootCode.bytes.length);
                @out.WriteBytes(field.rootCode.bytes.bytes, field.rootCode.bytes.offset, field.rootCode.bytes.length);
                if (field.fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                {
                    @out.WriteVLong(field.sumTotalTermFreq);
                }

                @out.WriteVLong(field.sumDocFreq);
                @out.WriteVInt(field.docCount);
                indexOut.WriteVLong(field.indexStartFP);
                WriteBytesRef(@out, field.minTerm);
                WriteBytesRef(@out, field.maxTerm);
            }

            @out.WriteLong(dirStart);
            CodecUtil.WriteFooter(@out);
            indexOut.WriteLong(indexDirStart);
            CodecUtil.WriteFooter(indexOut);
        }
    }

    private static void WriteBytesRef(Lucene.Store.IndexOutput @out, BytesRef bytes)
    {
        @out.WriteVInt(bytes.length);
        @out.WriteBytes(bytes.bytes, bytes.offset, bytes.length);
    }
}
