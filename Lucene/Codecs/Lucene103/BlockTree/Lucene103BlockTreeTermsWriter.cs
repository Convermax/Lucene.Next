using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Compress;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// <para>
/// Block-based terms index and dictionary writer.
/// </para>
/// <para>
/// Writes terms dict and index, block-encoding (column stride) each term's metadata for each set
/// of terms between two index terms.
/// </para>
/// <para>
/// Files:
/// </para>
/// <list type="bullet">
/// <item><description><c>.tim</c>: Term Dictionary</description></item>
/// <item><description><c>.tmd</c>: Term Metadata</description></item>
/// <item><description><c>.tip</c>: Term Index</description></item>
/// </list>
/// <para>
/// <para><b>Term Dictionary</b></para>
/// </para>
/// <para>
/// The .tim file contains the list of terms in each field along with per-term statistics (such as
/// docfreq) and per-term metadata (typically pointers to the postings list for that term in the
/// inverted index).
/// </para>
/// <para>
/// The .tim is arranged in blocks: with blocks containing a variable number of entries (by
/// default 25-48), where each entry is either a term or a reference to a sub-block.
/// </para>
/// <para>
/// NOTE: The term dictionary can plug into different postings implementations: the postings
/// writer/reader are actually responsible for encoding and decoding the Postings Metadata and Term
/// Metadata sections.
/// </para>
/// <list type="bullet">
/// <item><description>TermsDict (.tim) --&gt; Header, FieldDict^NumFields, Footer</description></item>
/// <item><description>FieldDict --&gt; <i>PostingsHeader</i>, NodeBlock^NumBlocks</description></item>
/// <item><description>NodeBlock --&gt; (OuterNode | InnerNode)</description></item>
/// <item><description>OuterNode --&gt; EntryCount, SuffixLength, Byte^SuffixLength, StatsLength, &lt;
///       TermStats &gt;^EntryCount, MetaLength,
///       &lt;<i>TermMetadata</i>&gt;^EntryCount</description></item>
/// <item><description>InnerNode --&gt; EntryCount, SuffixLength[,Sub?], Byte^SuffixLength, StatsLength,
///       &lt; TermStats ? &gt;^EntryCount, MetaLength, &lt;<i>TermMetadata ?
///       </i>&gt;^EntryCount</description></item>
/// <item><description>TermStats --&gt; DocFreq, TotalTermFreq</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteHeader">CodecHeader</see></description></item>
/// <item><description>EntryCount,SuffixLength,StatsLength,DocFreq,MetaLength --&gt; VInt</description></item>
/// <item><description>TotalTermFreq --&gt; VLong</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>Header is a <see cref="Lucene.Codecs.CodecUtil.WriteHeader">CodecHeader</see> storing the version information for
///       the BlockTree implementation.</description></item>
/// <item><description>DocFreq is the count of documents which contain the term.</description></item>
/// <item><description>TotalTermFreq is the total number of occurrences of the term. This is encoded as the
///       difference between the total number of occurrences and the DocFreq.</description></item>
/// <item><description>PostingsHeader and TermMetadata are plugged into by the specific postings implementation:
///       these contain arbitrary per-file data (such as parameters or versioning information) and
///       per-term data (such as pointers to inverted files).</description></item>
/// <item><description>For inner nodes of the tree, every entry will steal one bit to mark whether it points to
///       child nodes(sub-block). If so, the corresponding TermStats and TermMetaData are omitted.</description></item>
/// </list>
/// <para>
/// <para><b>Term Metadata</b></para>
/// </para>
/// <para>
/// The .tmd file contains the list of term metadata (such as trie index metadata) and field level
/// statistics (such as sum of total term freq).
/// </para>
/// <list type="bullet">
/// <item><description>TermsMeta (.tmd) --&gt; Header, NumFields, &lt;FieldStats&gt;^NumFields,
///       TermIndexLength, TermDictLength, Footer</description></item>
/// <item><description>FieldStats --&gt; FieldNumber, NumTerms, RootCodeLength, Byte^RootCodeLength,
///       SumTotalTermFreq?, SumDocFreq, DocCount, MinTerm, MaxTerm, IndexStartFP, TrieRootNodeFp,
///       IndexEndFp</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteHeader">CodecHeader</see></description></item>
/// <item><description>TermIndexLength, TermDictLength --&gt; Uint64</description></item>
/// <item><description>MinTerm,MaxTerm --&gt; VInt length followed by the byte[]</description></item>
/// <item><description>NumFields,FieldNumber,RootCodeLength,DocCount --&gt; VInt</description></item>
/// <item><description>NumTerms,SumTotalTermFreq,SumDocFreq,IndexStartFP,TrieRootNodeFp,IndexEndFp --&gt; VLong</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>FieldNumber is the fields number from <see cref="FieldInfos"/>. (.fnm)</description></item>
/// <item><description>NumTerms is the number of unique terms for the field.</description></item>
/// <item><description>RootCode points to the root block for the field.</description></item>
/// <item><description>SumDocFreq is the total number of postings, the number of term-document pairs across the
///       entire field.</description></item>
/// <item><description>DocCount is the number of documents that have at least one posting for this field.</description></item>
/// <item><description>MinTerm, MaxTerm are the lowest and highest term in this field.</description></item>
/// </list>
/// <para>
/// <para><b>Term Index</b></para>
/// </para>
/// <para>
/// The .tip file contains an index into the term dictionary, so that it can be accessed randomly.
/// The index is also used to determine when a given term cannot exist on disk (in the .tim file),
/// saving a disk seek.
/// </para>
/// <list type="bullet">
/// <item><description>TermsIndex (.tip) --&gt; Header, TrieIndex^NumFieldsFooter</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteHeader">CodecHeader</see>
///       &lt;!-- TODO: better describe trie output here --&gt;</description></item>
/// <item><description>TrieIndex --&gt; {trie&lt;byte[]&gt;}</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>The .tip file contains a separate trie for each field. The trie maps a term prefix to the
///       on-disk block that holds all terms starting with that prefix. Each field's IndexStartFP
///       points to its trie.</description></item>
/// <item><description>The trie stores its nodes in a depth-first order. Each node stores its output (if any) and
///       children's labels and file pointers. Nodes have various strategies to store their children,
///       decided by the distribution of the children's labels.</description></item>
/// <item><description>It's possible that an on-disk block would contain too many terms (more than the allowed
///       maximum (default: 48)). When this happens, the block is sub-divided into new blocks (called
///       "floor blocks"), and then the output in the trie for the block's prefix encodes the leading
///       byte of each sub-block, and its file pointer.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="Lucene103BlockTreeTermsReader"/>
public sealed class Lucene103BlockTreeTermsWriter : FieldsConsumer
{
    /// <summary>
    /// Suggested default value for the <c>minItemsInBlock</c> parameter to <see cref="Lucene103BlockTreeTermsWriter(SegmentWriteState, PostingsWriterBase, int, int)"/>.
    /// </summary>
    public static readonly int DEFAULT_MIN_BLOCK_SIZE = 25;
    /// <summary>
    /// Suggested default value for the <c>maxItemsInBlock</c> parameter to <see cref="Lucene103BlockTreeTermsWriter(SegmentWriteState, PostingsWriterBase, int, int)"/>.
    /// </summary>
    public static readonly int DEFAULT_MAX_BLOCK_SIZE = 48;
    private readonly IndexOutput metaOut;
    private readonly IndexOutput termsOut;
    private readonly IndexOutput indexOut;
    internal readonly int maxDoc;
    internal readonly int minItemsInBlock;
    internal readonly int maxItemsInBlock;
    internal readonly int version;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    private readonly IList<ByteBuffersDataOutput> fields = new List<ByteBuffersDataOutput>();
    /// <summary>
    /// Create a new writer. The number of items (terms or sub-blocks) per block will aim to be between
    /// minItemsPerBlock and maxItemsPerBlock, though in some cases the blocks may be smaller than the
    /// min.
    /// </summary>
    public Lucene103BlockTreeTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter, int minItemsInBlock, int maxItemsInBlock) : this(state, postingsWriter, minItemsInBlock, maxItemsInBlock, Lucene103BlockTreeTermsReader.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Expert constructor that allows configuring the version, used for bw tests.
    /// </summary>
    public Lucene103BlockTreeTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter, int minItemsInBlock, int maxItemsInBlock, int version)
    {
        ValidateSettings(minItemsInBlock, maxItemsInBlock);
        this.minItemsInBlock = minItemsInBlock;
        this.maxItemsInBlock = maxItemsInBlock;
        if (version < Lucene103BlockTreeTermsReader.VERSION_START || version > Lucene103BlockTreeTermsReader.VERSION_CURRENT)
        {
            throw new ArgumentException("Expected version in range [" + Lucene103BlockTreeTermsReader.VERSION_START + ", " + Lucene103BlockTreeTermsReader.VERSION_CURRENT + "], but got " + version);
        }

        this.version = version;
        this.maxDoc = state.segmentInfo.MaxDoc();
        this.fieldInfos = state.fieldInfos;
        this.postingsWriter = postingsWriter;
        string termsName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene103BlockTreeTermsReader.TERMS_EXTENSION);
        termsOut = state.directory.CreateOutput(termsName, state.context);
        IndexOutput metaOut = null, indexOut = null;
        try
        {
            CodecUtil.WriteIndexHeader(termsOut, Lucene103BlockTreeTermsReader.TERMS_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene103BlockTreeTermsReader.TERMS_INDEX_EXTENSION);
            indexOut = state.directory.CreateOutput(indexName, state.context);
            CodecUtil.WriteIndexHeader(indexOut, Lucene103BlockTreeTermsReader.TERMS_INDEX_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene103BlockTreeTermsReader.TERMS_META_EXTENSION);
            metaOut = state.directory.CreateOutput(metaName, state.context);
            CodecUtil.WriteIndexHeader(metaOut, Lucene103BlockTreeTermsReader.TERMS_META_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            // have consumer write its format/header
            postingsWriter.Init(metaOut, state);
            this.metaOut = metaOut;
            this.indexOut = indexOut;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, metaOut, termsOut, indexOut);
            throw;
        }
    }

    /// <summary>
    /// Throws <c>IllegalArgumentException</c> if any of these settings is invalid.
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
            if (Asserts.Enabled && !(lastField == null || string.CompareOrdinal(lastField, field) < 0))
                throw new InvalidOperationException("lastField==null||lastField.CompareTo(field)<0");
            lastField = field;
            // if (DEBUG) System.out.println("\nBTTW.write seg=" + segment + " field=" + field);
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                continue;
            }

            TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = new TermsWriter(fieldInfos.FieldInfo(field), this);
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
            return "TERM: " + ToStringUtils.BytesRefToString(termBytes);
        }
    }

    private sealed class PendingBlock : PendingEntry
    {
        public readonly BytesRef prefix;
        public readonly long fp;
        public TrieBuilder index;
        public IList<TrieBuilder> subIndices;
        public readonly bool hasTerms;
        public readonly bool isFloor;
        public readonly int floorLeadByte;
        public PendingBlock(BytesRef prefix, long fp, bool hasTerms, bool isFloor, int floorLeadByte, IList<TrieBuilder> subIndices) : base(false)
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

        public void CompileIndex(IList<PendingBlock> blocks, ByteBuffersDataOutput scratchBytes)
        {
            if (Asserts.Enabled && !((isFloor && blocks.Count > 1) || (isFloor == false && blocks.Count == 1)))
                throw new InvalidOperationException("isFloor=" + isFloor + " blocks=" + JavaText.Format(blocks));
            if (Asserts.Enabled && !(this == blocks[0]))
                throw new InvalidOperationException("this==blocks[0]");
            if (Asserts.Enabled && !(scratchBytes.Size() == 0))
                throw new InvalidOperationException("scratchBytes.Count==0");
            BytesRef floorData = null;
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
                    scratchBytes.WriteByte((byte)sub.floorLeadByte);
                    if (Asserts.Enabled && !(sub.fp > fp))
                        throw new InvalidOperationException("sub.fp>fp");
                    scratchBytes.WriteVLong((sub.fp - fp) << 1 | (sub.hasTerms ? 1L : 0L));
                }

                floorData = new BytesRef(scratchBytes.ToArrayCopy());
            }

            TrieBuilder trieBuilder = TrieBuilder.BytesRefToTrie(prefix, new TrieBuilder.Output(fp, hasTerms, floorData));
            scratchBytes.Reset();
            // Copy over index for all sub-blocks
            foreach (PendingBlock block in blocks)
            {
                if (block.subIndices != null)
                {
                    foreach (TrieBuilder subIndex in block.subIndices)
                    {
                        trieBuilder.Append(subIndex);
                    }

                    block.subIndices = null;
                }
            }

            index = trieBuilder;
            if (Asserts.Enabled && !(subIndices == null))
                throw new InvalidOperationException("subIndices==null"); /*
      Writer w = new OutputStreamWriter(new FileOutputStream("out.dot"));
      Util.toDot(index, w, false, false);
      System.out.println("SAVED to out.dot");
      w.close();
      */
        }
    }

    private readonly ByteBuffersDataOutput scratchBytes = ByteBuffersDataOutput.NewResettableInstance();
    private class StatsWriter
    {
        private readonly DataOutput @out;
        private readonly bool hasFreqs;
        private int singletonCount;
        internal StatsWriter(DataOutput @out, bool hasFreqs)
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
            // if (DEBUG2) {
            //  BytesRef br = new BytesRef(lastTerm.bytes());
            //  br.length = prefixLength;
            //  System.out.println("writeBlocks: seg=" + segment + " prefix=" +
            // ToStringUtils.bytesRefToString(br) + " count=" + count);
            // }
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
                    PendingTerm term = (PendingTerm)ent;
                    if (term.termBytes.Length == prefixLength)
                    {
                        // Suffix is 0, i.e. prefix 'foo' and term is
                        // 'foo' so the term has empty string suffix
                        // in this block
                        if (Asserts.Enabled && !(lastSuffixLeadLabel == -1))
                            throw new InvalidOperationException("i=" + i + " lastSuffixLeadLabel=" + lastSuffixLeadLabel);
                        suffixLeadLabel = -1;
                    }
                    else
                    {
                        suffixLeadLabel = term.termBytes[prefixLength] & (byte)0xff;
                    }
                }
                else
                {
                    PendingBlock block = (PendingBlock)ent;
                    if (Asserts.Enabled && !(block.prefix.length > prefixLength))
                        throw new InvalidOperationException("block.prefix.length>prefixLength");
                    suffixLeadLabel = block.prefix.bytes[block.prefix.offset + prefixLength] & (byte)0xff;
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
            firstBlock.CompileIndex(newBlocks, this.pclass.scratchBytes);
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
            if (Asserts.Enabled && !(end > start))
                throw new InvalidOperationException("end>start");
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
            IList<TrieBuilder> subIndices;
            bool absolute = true;
            if (isLeafBlock)
            {
                // Block contains only ordinary terms:
                subIndices = null;
                StatsWriter statsWriter = new StatsWriter(this.statsWriter, fieldInfo.GetIndexOptions() != IndexOptions.DOCS);
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (Asserts.Enabled && !ent.isTerm)
                        throw new InvalidOperationException("i=" + i);
                    PendingTerm term = (PendingTerm)ent;
                    if (Asserts.Enabled && !StringHelper.StartsWith(term.termBytes, prefix))
                        throw new InvalidOperationException(term + " prefix=" + prefix);
                    BlockTermState state = term.state;
                    int suffixLength = term.termBytes.Length - prefixLength;
                    // if (DEBUG2) {
                    //  BytesRef suffixBytes = new BytesRef(suffixLength);
                    //  System.arraycopy(term.termBytes, prefixLength, suffixBytes.bytes, 0, suffixLength);
                    //  suffixBytes.length = suffixLength;
                    //  System.out.println("    write term suffixLength=" +
                    // ToStringUtils.bytesRefToString(suffixBytes));
                    // }
                    // For leaf block we write suffixLength straight
                    suffixLengthsWriter.WriteVInt(suffixLength);
                    suffixWriter.Append(term.termBytes, prefixLength, suffixLength);
                    if (Asserts.Enabled && !(floorLeadLabel == -1 || (term.termBytes[prefixLength] & 0xff) >= floorLeadLabel))
                        throw new InvalidOperationException("floorLeadLabel==-1||(term.termBytes[prefixLength]&0xff)>=floorLeadLabel");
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
                subIndices = new List<TrieBuilder>();
                StatsWriter statsWriter = new StatsWriter(this.statsWriter, fieldInfo.GetIndexOptions() != IndexOptions.DOCS);
                for (int i = start; i < end; i++)
                {
                    PendingEntry ent = pending[i];
                    if (ent.isTerm)
                    {
                        PendingTerm term = (PendingTerm)ent;
                        if (Asserts.Enabled && !StringHelper.StartsWith(term.termBytes, prefix))
                            throw new InvalidOperationException(term + " prefix=" + prefix);
                        BlockTermState state = term.state;
                        int suffixLength = term.termBytes.Length - prefixLength;
                        suffixLengthsWriter.WriteVInt(suffixLength << 1);
                        suffixWriter.Append(term.termBytes, prefixLength, suffixLength);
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
                        PendingBlock block = (PendingBlock)ent;
                        if (Asserts.Enabled && !StringHelper.StartsWith(block.prefix, prefix))
                            throw new InvalidOperationException("StringHelper.StartsWith(block.prefix,prefix)");
                        int suffixLength = block.prefix.length - prefixLength;
                        if (Asserts.Enabled && !StringHelper.StartsWith(block.prefix, prefix))
                            throw new InvalidOperationException("StringHelper.StartsWith(block.prefix,prefix)");
                        if (Asserts.Enabled && !(suffixLength > 0))
                            throw new InvalidOperationException("suffixLength>0");
                        // For non-leaf block we borrow 1 bit to record
                        // if entry is term or sub-block:f
                        suffixLengthsWriter.WriteVInt((suffixLength << 1) | 1);
                        suffixWriter.Append(block.prefix.bytes, prefixLength, suffixLength);
                        if (Asserts.Enabled && !(floorLeadLabel == -1 || (block.prefix.bytes[prefixLength] & 0xff) >= floorLeadLabel))
                            throw new InvalidOperationException("floorLeadLabel=" + floorLeadLabel + " suffixLead=" + (block.prefix.bytes[prefixLength] & 0xff));
                        if (Asserts.Enabled && !(block.fp < startFP))
                            throw new InvalidOperationException("block.fp<startFP");
                        suffixLengthsWriter.WriteVLong(startFP - block.fp);
                        subIndices.Add(block.index);
                    }
                }

                statsWriter.Finish();
                if (Asserts.Enabled && !(subIndices.Count != 0))
                    throw new InvalidOperationException("subIndices.Count!=0");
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
                    if (spareWriter.Size() < suffixWriter.Length() - (suffixWriter.Length() >>> 2))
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

            long token = ((long)suffixWriter.Length()) << 3;
            if (isLeafBlock)
            {
                token |= 0x04L;
            }

            token |= (long)compressionAlg;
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
            int numSuffixBytes = unchecked((int)suffixLengthsWriter.Size());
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
            int numStatsBytes = checked((int)statsWriter.Size());
            this.pclass.termsOut.WriteVInt(numStatsBytes);
            statsWriter.CopyTo(this.pclass.termsOut);
            statsWriter.Reset();
            this.pclass.// Write term meta data byte[] blob
            termsOut.WriteVInt((int)metaWriter.Size());
            metaWriter.CopyTo(this.pclass.termsOut);
            metaWriter.Reset();
            if (hasFloorLeadLabel)
            {
                // We already allocated to length+1 above:
                prefix.bytes[prefix.length++] = (byte)floorLeadLabel;
            }

            return new PendingBlock(prefix, startFP, hasTerms, isFloor, floorLeadLabel, subIndices);
        }

        internal TermsWriter(FieldInfo fieldInfo, Lucene103BlockTreeTermsWriter pclass)
        {
            this.fieldInfo = fieldInfo;
            if (Asserts.Enabled && !(fieldInfo.GetIndexOptions() != IndexOptions.NONE))
                throw new InvalidOperationException("fieldInfo.GetIndexOptions()!=IndexOptions.NONE");
            this.pclass = pclass;
            docsSeen = new FixedBitSet(this.pclass.maxDoc);
            this.pclass.postingsWriter.SetField(fieldInfo);
        }

        /// <summary>
        /// Writes one term's worth of postings.
        /// </summary>
        public virtual void Write(BytesRef text, TermsEnum termsEnum, NormsProducer norms)
        {
            BlockTermState state = this.pclass.postingsWriter.WriteTerm(text, termsEnum, docsSeen, norms);
            if (state != null)
            {
                if (Asserts.Enabled && !(state.docFreq != 0))
                    throw new InvalidOperationException("state.docFreq!=0");
                if (Asserts.Enabled && !(fieldInfo.GetIndexOptions() == IndexOptions.DOCS || state.totalTermFreq >= state.docFreq))
                    throw new InvalidOperationException("postingsWriter=" + this.pclass.postingsWriter);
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
            int prefixLength = Arrays.Mismatch(lastTerm.Bytes(), 0, lastTerm.Length(), text.bytes, text.offset, text.offset + text.length);
            if (prefixLength == -1)
            {
                // Only happens for the first term, if it is empty
                if (Asserts.Enabled && !(lastTerm.Length() == 0))
                    throw new InvalidOperationException("lastTerm.Length()==0");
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
                // Arrays.toString(prefixStarts));
                // Add empty term to force closing of all final blocks:
                PushTerm(new BytesRef());
                // TODO: if pending.size() is already 1 with a non-zero prefix length
                // we can save writing a "degenerate" root block, but we have to
                // fix all the places that assume the root block's prefix is the empty string:
                PushTerm(new BytesRef());
                WriteBlocks(0, pending.Count);
                // We better have one final "root" block:
                if (Asserts.Enabled && !(pending.Count == 1 && !pending[0].isTerm))
                    throw new InvalidOperationException("pending.size()=" + pending.Count + " pending=" + JavaText.Format(pending));
                PendingBlock root = (PendingBlock)pending[0];
                if (Asserts.Enabled && !(root.prefix.length == 0))
                    throw new InvalidOperationException("root.prefix.length==0");
                if (Asserts.Enabled && !(root.index.GetEmptyOutput() != null))
                    throw new InvalidOperationException("root.index.GetEmptyOutput()!=null");
                ByteBuffersDataOutput metaOut = new ByteBuffersDataOutput();
                this.pclass.fields.Add(metaOut);
                metaOut.WriteVInt(fieldInfo.number);
                metaOut.WriteVLong(numTerms);
                if (Asserts.Enabled && !(fieldInfo.GetIndexOptions() != IndexOptions.NONE))
                    throw new InvalidOperationException("fieldInfo.GetIndexOptions()!=IndexOptions.NONE");
                if (fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                {
                    metaOut.WriteVLong(sumTotalTermFreq);
                }

                metaOut.WriteVLong(sumDocFreq);
                metaOut.WriteVInt(docsSeen.Cardinality());
                WriteBytesRef(metaOut, new BytesRef(firstPendingTerm.termBytes));
                WriteBytesRef(metaOut, new BytesRef(lastPendingTerm.termBytes));
                root.index.Save(metaOut, this.pclass.indexOut); // System.out.println("  write trie " + indexStartFP + " field=" + fieldInfo.name);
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
                if (Asserts.Enabled && !(sumTotalTermFreq == 0 || fieldInfo.GetIndexOptions() == IndexOptions.DOCS && sumTotalTermFreq == -1))
                    throw new InvalidOperationException("sumTotalTermFreq==0||fieldInfo.GetIndexOptions()==IndexOptions.DOCS&&sumTotalTermFreq==-1");
                if (Asserts.Enabled && !(sumDocFreq == 0))
                    throw new InvalidOperationException("sumDocFreq==0");
                if (Asserts.Enabled && !(docsSeen.Cardinality() == 0))
                    throw new InvalidOperationException("docsSeen.Cardinality()==0");
            }
        }

        private readonly ByteBuffersDataOutput suffixLengthsWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly BytesRefBuilder suffixWriter = new BytesRefBuilder();
        private readonly ByteBuffersDataOutput statsWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput metaWriter = ByteBuffersDataOutput.NewResettableInstance();
        private readonly ByteBuffersDataOutput spareWriter = ByteBuffersDataOutput.NewResettableInstance();
        private byte[] spareBytes = BytesRef.EMPTY_BYTES;
        private LZ4.HighCompressionHashTable compressionHashTable;
        private Lucene103BlockTreeTermsWriter pclass;
    }

    private bool closed;
    public override void Dispose()
    {
        if (closed)
        {
            return;
        }

        closed = true;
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
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, metaOut, termsOut, indexOut, postingsWriter);
            throw;
        }

        IOUtils.Dispose(metaOut, termsOut, indexOut, postingsWriter);
    }

    private static void WriteBytesRef(DataOutput @out, BytesRef bytes)
    {
        @out.WriteVInt(bytes.length);
        @out.WriteBytes(bytes.bytes, bytes.offset, bytes.length);
    }
}
