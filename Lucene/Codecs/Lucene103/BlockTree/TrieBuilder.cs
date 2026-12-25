using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.Lucene103.BlockTree.TrieBuilder;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// <para>
/// A builder to build prefix tree (trie) as the index of block tree, and can be saved to disk.
/// </para>
/// <para>
/// Entries are stored in a compact prefix-coded byte buffer during building. The first non-empty
/// key (minKey) is stored separately so that <c>Append</c> can re-encode only that one entry and
/// bulk-copy the remaining bytes. At <c>Save</c> time the trie structure is reconstructed
/// on-the-fly using a frontier array and serialized to disk in a single pass.
/// </para>
/// <para>
/// Memory usage is O(total encoded bytes) during building and O(max key depth) during save.
/// </para>
/// </summary>
internal class TrieBuilder
{
    internal static readonly int SIGN_NO_CHILDREN = 0x00;
    internal static readonly int SIGN_SINGLE_CHILD_WITH_OUTPUT = 0x01;
    internal static readonly int SIGN_SINGLE_CHILD_WITHOUT_OUTPUT = 0x02;
    internal static readonly int SIGN_MULTI_CHILDREN = 0x03;
    internal static readonly int LEAF_NODE_HAS_TERMS = 1 << 5;
    internal static readonly int LEAF_NODE_HAS_FLOOR = 1 << 6;
    internal static readonly long NON_LEAF_NODE_HAS_TERMS = 1L << 1;
    internal static readonly long NON_LEAF_NODE_HAS_FLOOR = 1L << 0;
    /// <summary>
    /// The output describing the term block the prefix point to.
    /// </summary>
    /// <param name = "fp">the file pointer to the on-disk terms block which a trie node points to.</param>
    /// <param name = "hasTerms">false if this on-disk block consists entirely of pointers to child blocks.</param>
    /// <param name = "floorData">will be non-null when a large block of terms sharing a single trie prefix is
    ///     split into multiple on-disk blocks.</param>
    internal record Output(long fp, bool hasTerms, BytesRef floorData)
    {
    }

    // ====== Prefix-coded buffer entry format ======
    // Each entry:
    //   [prefixLen: vInt] [suffixLen: vInt] [suffix: bytes]
    //   [fp: vLong] [hasTerms: byte (0/1)] [floorDataLen: vInt] [floorData: bytes]
    //
    // The first non-empty-key entry (minKey) is stored separately and NOT in the buffer.
    // Buffer entries start from the second entry onward, prefix-encoded against their predecessor.
    /// <summary>
    /// Output for the empty ("") key, if any.
    /// </summary>
    private Output emptyOutput;
    /// <summary>
    /// The first non-empty key, stored separately from the buffer.
    /// </summary>
    private readonly BytesRef minKey;
    /// <summary>
    /// Output for minKey. Null if there is no non-empty key entry.
    /// </summary>
    private Output minOutput;
    /// <summary>
    /// Buffer holding all entries after minKey, prefix-encoded.
    /// </summary>
    private readonly ByteBuffersDataOutput buffer = new ByteBuffersDataOutput();
    /// <summary>
    /// The last key appended. Since entries are always appended in sorted order this doubles as the
    /// lexicographically largest key for ordered-append assertions.
    /// </summary>
    private readonly BytesRefBuilder lastKey = new BytesRefBuilder();
    /// <summary>
    /// The maximum key length across all entries.
    /// </summary>
    private int maxKeyDepth;
    internal static TrieBuilder BytesRefToTrie(BytesRef k, Output v)
    {
        return new TrieBuilder(k, v);
    }

    private TrieBuilder(BytesRef k, Output v)
    {
        minKey = BytesRef.DeepCopyOf(k);
        maxKeyDepth = k.length;
        if (k.length == 0)
        {
            emptyOutput = v;
        }
        else
        {
            minOutput = v;
            lastKey.CopyBytes(k);
        }
    }

    /// <summary>
    /// Append all (K, V) pairs from the given trie into this one. The given trie builder need to
    /// ensure its keys greater or equals than max key of this one.
    /// </summary>
    internal virtual void Append(TrieBuilder other)
    {
        if (Asserts.Enabled && !(this.lastKey.Get().CompareTo(other.minKey) < 0))
            throw new InvalidOperationException("this.lastKey.Get().CompareTo(other.minKey)<0");
        if (other.emptyOutput != null && this.emptyOutput == null)
        {
            this.emptyOutput = other.emptyOutput;
        }

        if (other.minOutput != null)
        {
            try
            {
                // Encode and append the min entry in 'other' into the buffer, prefix-encoded against
                // lastKey.
                BytesRef lastKeyRef = lastKey.Get();
                int mismatch = Arrays.Mismatch(lastKeyRef.bytes, lastKeyRef.offset, lastKeyRef.offset + lastKeyRef.length, other.minKey.bytes, other.minKey.offset, other.minKey.offset + other.minKey.length);
                if (mismatch == -1)
                {
                    mismatch = Math.Min(lastKeyRef.length, other.minKey.length);
                }

                int suffixLen = other.minKey.length - mismatch;
                buffer.WriteVInt(mismatch);
                buffer.WriteVInt(suffixLen);
                buffer.WriteBytes(other.minKey.bytes, other.minKey.offset + mismatch, suffixLen);
                buffer.WriteVLong(other.minOutput.fp);
                buffer.WriteByte((byte)(other.minOutput.hasTerms ? 1 : 0));
                if (other.minOutput.floorData != null)
                {
                    BytesRef floorData = other.minOutput.floorData;
                    buffer.WriteVInt(floorData.length);
                    buffer.WriteBytes(floorData.bytes, floorData.offset, floorData.length);
                }
                else
                {
                    buffer.WriteVInt(0);
                }

                // Remaining buffer entries in 'other' are prefix-encoded against other.minKey which now
                // equals our lastKey, so bulk-copy is safe without re-encoding.
                if (other.buffer.Size() > 0)
                {
                    ByteBuffersDataInput otherIn = other.buffer.ToDataInput();
                    buffer.CopyBytes(otherIn, otherIn.Length());
                }
            }
            catch (IOException e)
            {
                throw new IOException("should not happen on in-memory buffer", e);
            }
        }

        lastKey.CopyBytes(other.lastKey);
        this.maxKeyDepth = Math.Max(this.maxKeyDepth, other.maxKeyDepth);
    }

    internal virtual Output GetEmptyOutput()
    {
        return emptyOutput;
    }

    // ====== Entry iteration (shared by visit and saveNodes) ======
    /// <summary>
    /// <para>
    /// Iterates over all non-empty-key entries: first the separately-stored minKey, then the
    /// prefix-coded buffer entries. Maintains a reusable key buffer and exposes the prefix length from
    /// the encoding, which equals the common prefix length with the preceding key.
    /// </para>
    /// <para>
    /// Supports two-phase iteration via <c>ReadHeader()</c> and <c>ReadBody()</c>: after
    /// readHeader(), <c>Key</c> still holds the previous key's bytes (the new suffix has not been
    /// written yet), and <c>PrefixLen</c> gives the boundary for freezing. After readBody(), <c>Key</c> is updated to the current key.
    /// </para>
    /// </summary>
    internal class EntryIterator
    {
        private readonly ByteBuffersDataInput @in;
        private bool minKeyConsumed;
        internal bool headerRead = false;
        // header
        internal int suffixLen;
        internal int prefixLen;
        private readonly TrieBuilder pclass;

        // body
        internal byte[] key;
        internal int keyLen;
        internal Output output;
        internal EntryIterator(TrieBuilder pclass)
        {
            this.pclass = pclass;
            key = new byte[Math.Max(this.pclass.maxKeyDepth, 1)];
            Array.Copy(this.pclass.minKey.bytes, this.pclass.minKey.offset, key, 0, this.pclass.minKey.length);
            keyLen = 0;
            minKeyConsumed = this.pclass.minOutput == null;
            @in = this.pclass.buffer.Size() > 0 ? this.pclass.buffer.ToDataInput() : null;
        }

        internal virtual bool HasNext()
        {
            if (!minKeyConsumed)
                return true;
            return @in != null && @in.Position() < @in.Length();
        }

        /// <summary>
        /// <para>
        /// Phase 1: Read only the header (prefixLen and suffixLen).
        /// </para>
        /// <para>
        /// After this call, <c>Key</c>[0..keyLen) still contains the <i>previous</i> key's bytes
        /// because the new suffix has not been written yet. This allows the caller to use key[] safely
        /// for freezing nodes between depth keyLen and prefixLen.
        /// </para>
        /// </summary>
        internal virtual void ReadHeader()
        {
            if (Asserts.Enabled && !(headerRead == false))
                throw new InvalidOperationException("headerRead==false");
            headerRead = true;
            if (!minKeyConsumed)
            {
                prefixLen = 0;
                suffixLen = this.pclass.minKey.length;
                return;
            }

            prefixLen = @in.ReadVInt();
            suffixLen = @in.ReadVInt();
        }

        /// <summary>
        /// <para>
        /// Phase 2: Read the suffix bytes (overwriting key[prefixLen..]) and the output.
        /// </para>
        /// <para>
        /// After this call, <c>Key</c>[0..keyLen) holds the <i>current</i> key and <c>Output</c> holds the current entry's output.
        /// </para>
        /// </summary>
        internal virtual void ReadBody()
        {
            if (Asserts.Enabled && !(headerRead == true))
                throw new InvalidOperationException("headerRead==true");
            headerRead = false;
            if (!minKeyConsumed)
            {
                keyLen = this.pclass.minKey.length;
                output = this.pclass.minOutput;
                minKeyConsumed = true;
                return;
            }

            keyLen = prefixLen + suffixLen;
            @in.ReadBytes(key, prefixLen, suffixLen);
            long fp = @in.ReadVLong();
            bool hasTerms = @in.ReadByte() == 1;
            int floorDataLen = @in.ReadVInt();
            BytesRef floorData = null;
            if (floorDataLen > 0)
            {
                byte[] fd = new byte[floorDataLen];
                @in.ReadBytes(fd, 0, floorDataLen);
                floorData = new BytesRef(fd);
            }

            output = new Output(fp, hasTerms, floorData);
        }
    }

    internal virtual void Save(DataOutput meta, IndexOutput index)
    {
        meta.WriteVLong(index.GetFilePointer());
        meta.WriteVLong(SaveNodes(index));
        // additional 8 bytes for over-reading
        index.WriteLong(0L);
        meta.WriteVLong(index.GetFilePointer());
    }

    // ====== Frontier-based save ======
    /// <summary>
    /// A frontier slot for one depth level. frontier[d] represents the trie node at depth d on the
    /// path from root to the last inserted key.
    /// </summary>
    private class FrontierNode
    {
        internal Output output;
        internal int childrenNum;
        internal int[] childLabels;
        internal long[] childFps;
        internal FrontierNode()
        {
            childLabels = new int[4];
            childFps = new long[4];
        }

        internal virtual void Reset()
        {
            output = null;
            childrenNum = 0;
        }

        internal virtual void AddChild(int label, long fp)
        {
            childLabels = ArrayUtil.Grow(childLabels, childrenNum + 1);
            childFps = ArrayUtil.Grow(childFps, childrenNum + 1);
            childLabels[childrenNum] = label;
            childFps[childrenNum] = fp;
            childrenNum++;
        }
    }

    /// <summary>
    /// <para>
    /// Reconstruct the trie from the prefix-coded entries and serialize it to disk.
    /// </para>
    /// <para>
    /// Uses a two-phase iteration: readHeader() exposes the prefixLen (which is the common prefix
    /// length with the previous key, already encoded in the buffer at append time) while key[] still
    /// holds the previous key's content — this allows freezeFrom() to read the correct labels without
    /// maintaining a separate prevKey copy. readBody() then overwrites key[] with the current entry.
    /// </para>
    /// </summary>
    internal virtual long SaveNodes(IndexOutput index)
    {
        long startFP = index.GetFilePointer();
        FrontierNode[] frontier = new FrontierNode[maxKeyDepth + 1];
        for (int i = 0; i <= maxKeyDepth; i++)
        {
            frontier[i] = new FrontierNode();
        }

        frontier[0].output = emptyOutput;
        EntryIterator iter = new EntryIterator(this);
        while (iter.HasNext())
        {
            // Phase 1: read prefixLen only; iter.key still holds the previous key's bytes.
            int prevKeyLen = iter.keyLen;
            iter.ReadHeader();
            // Freeze frontier nodes from prevKeyLen down to iter.prefixLen.
            // On the first entry prevKeyLen == 0 and prefixLen == 0, so the loop is a no-op.
            FreezeFrom(iter.key, prevKeyLen, iter.prefixLen, frontier, startFP, index);
            // Phase 2: read suffix + output; iter.key now holds the current key.
            iter.ReadBody();
            frontier[iter.keyLen].output = iter.output;
        }

        // Freeze all remaining nodes for the last key.
        FreezeFrom(iter.key, iter.keyLen, 0, frontier, startFP, index);
        return FreezeNode(frontier[0], startFP, index);
    }

    /// <summary>
    /// Freeze frontier nodes from depth <c>keyLen</c> down to depth <c>toDepth + 1</c>. Each frozen
    /// node's fp is registered as a child of its parent (one level up).
    /// </summary>
    private void FreezeFrom(byte[] key, int keyLen, int toDepth, FrontierNode[] frontier, long startFP, IndexOutput index)
    {
        for (int d = keyLen; d > toDepth; d--)
        {
            long fp = FreezeNode(frontier[d], startFP, index);
            frontier[d - 1].AddChild(key[d - 1] & 0xFF, fp);
            frontier[d].Reset();
        }
    }

    /// <summary>
    /// Serialize a single frontier node to the index output and return its fp (relative to startFP).
    /// </summary>
    private long FreezeNode(FrontierNode node, long startFP, IndexOutput index)
    {
        int childrenNum = node.childrenNum;
        if (childrenNum == 0)
        {
            if (Asserts.Enabled && !(node.output != null))
                throw new InvalidOperationException("leaf nodes should have output.");
            long bottomFpOne = index.GetFilePointer() - startFP;
            Output output = node.output;
            int outputFpBytes = BytesRequiredVLong(output.fp);
            int headerOne = SIGN_NO_CHILDREN | ((outputFpBytes - 1) << 2) | (output.hasTerms ? LEAF_NODE_HAS_TERMS : 0) | (output.floorData != null ? LEAF_NODE_HAS_FLOOR : 0);
            index.WriteByte((byte)headerOne);
            WriteLongNBytes(output.fp, outputFpBytes, index);
            if (output.floorData != null)
            {
                index.WriteBytes(output.floorData.bytes, output.floorData.offset, output.floorData.length);
            }

            return bottomFpOne;
        }

        if (childrenNum == 1)
        {
            long bottomFpAnother = index.GetFilePointer() - startFP;
            long childDeltaFp = bottomFpAnother - node.childFps[0];
            if (Asserts.Enabled && !(childDeltaFp > 0))
                throw new InvalidOperationException("parent node is always written after children: " + childDeltaFp);
            int childFpBytes = BytesRequiredVLong(childDeltaFp);
            int encodedOutputFpBytesAnother = node.output == null ? 0 : BytesRequiredVLong(node.output.fp << 2);
            int sign = node.output != null ? SIGN_SINGLE_CHILD_WITH_OUTPUT : SIGN_SINGLE_CHILD_WITHOUT_OUTPUT;
            int headerAnother = sign | ((childFpBytes - 1) << 2) | ((encodedOutputFpBytesAnother - 1) << 5);
            index.WriteByte((byte)headerAnother);
            index.WriteByte((byte)node.childLabels[0]);
            WriteLongNBytes(childDeltaFp, childFpBytes, index);
            if (node.output != null)
            {
                Output output = node.output;
                long encodedFp = EncodeFP(output);
                WriteLongNBytes(encodedFp, encodedOutputFpBytesAnother, index);
                if (output.floorData != null)
                {
                    index.WriteBytes(output.floorData.bytes, output.floorData.offset, output.floorData.length);
                }
            }

            return bottomFpAnother;
        }

        // Multi-children
        long bottomFp = index.GetFilePointer() - startFP;
        int minLabel = node.childLabels[0];
        int maxLabel = node.childLabels[childrenNum - 1];
        if (Asserts.Enabled && !(maxLabel > minLabel))
            throw new InvalidOperationException("maxLabel>minLabel");
        ChildSaveStrategy childSaveStrategy = ChildSaveStrategyUtils.Choose(minLabel, maxLabel, childrenNum).Value;
        int strategyBytes = childSaveStrategy.NeedBytes(minLabel, maxLabel, childrenNum);
        if (Asserts.Enabled && !(strategyBytes > 0 && strategyBytes <= 32))
            throw new InvalidOperationException("strategyBytes>0&&strategyBytes<=32");
        long maxChildDeltaFp = bottomFp - node.childFps[0];
        if (Asserts.Enabled && !(maxChildDeltaFp > 0))
            throw new InvalidOperationException("parent always written after all children");
        int childrenFpBytes = BytesRequiredVLong(maxChildDeltaFp);
        int encodedOutputFpBytes = node.output == null ? 1 : BytesRequiredVLong(node.output.fp << 2);
        int header = SIGN_MULTI_CHILDREN | ((childrenFpBytes - 1) << 2) | ((node.output != null ? 1 : 0) << 5) | ((encodedOutputFpBytes - 1) << 6) | (((int)childSaveStrategy) << 9) | ((strategyBytes - 1) << 11) | (minLabel << 16);
        WriteLongNBytes(header, 3, index);
        if (node.output != null)
        {
            Output output = node.output;
            long encodedFp = EncodeFP(output);
            WriteLongNBytes(encodedFp, encodedOutputFpBytes, index);
            if (output.floorData != null)
            {
                index.WriteByte((byte)(childrenNum - 1));
            }
        }

        long strategyStartFp = index.GetFilePointer();
        childSaveStrategy.Save(node.childLabels, childrenNum, strategyBytes, index);
        if (Asserts.Enabled && !(index.GetFilePointer() == strategyStartFp + strategyBytes))
            throw new InvalidOperationException(childSaveStrategy.Name() + " strategy bytes compute error, computed: " + strategyBytes + " actual: " + (index.GetFilePointer() - strategyStartFp));
        for (int i = 0; i < childrenNum; i++)
        {
            if (Asserts.Enabled && !(bottomFp > node.childFps[i]))
                throw new InvalidOperationException("parent always written after all children");
            WriteLongNBytes(bottomFp - node.childFps[i], childrenFpBytes, index);
        }

        if (node.output != null && node.output.floorData != null)
        {
            BytesRef floorData = node.output.floorData;
            index.WriteBytes(floorData.bytes, floorData.offset, floorData.length);
        }

        return bottomFp;
    }

    private long EncodeFP(Output output)
    {
        if (Asserts.Enabled && !(output.fp < 1L << 62))
            throw new InvalidOperationException("output.fp<1L<<62");
        return (output.floorData != null ? NON_LEAF_NODE_HAS_FLOOR : 0) | (output.hasTerms ? NON_LEAF_NODE_HAS_TERMS : 0) | (output.fp << 2);
    }

    private static int BytesRequiredVLong(long v)
    {
        return sizeof(long) - (LongUtils.NumberOfLeadingZeros(v | 1) >>> 3);
    }

    /// <summary>
    /// <para>
    /// Write the first (LSB order) n bytes of the given long v into the DataOutput.
    /// </para>
    /// <para>
    /// This differs from writeVLong because it can write more bytes than would be needed for vLong
    /// when the incoming int n is larger.
    /// </para>
    /// </summary>
    private static void WriteLongNBytes(long v, int n, DataOutput @out)
    {
        for (int i = 0; i < n; i++)
        {
            @out.WriteByte((byte)v);
            v >>>= 8;
        }

        if (Asserts.Enabled && !(v == 0))
            throw new InvalidOperationException("v==0");
    }

    internal enum ChildSaveStrategy
    {
        // /**
        //  * Store children labels in a bitset, this is likely the most efficient storage as we can
        //  * compute position with bitCount instruction, so we give it the highest priority.
        //  */
        /// <summary>
        /// Store children labels in a bitset, this is likely the most efficient storage as we can
        /// compute position with bitCount instruction, so we give it the highest priority.
        /// </summary>
        BITS = 2,
        // /**
        //  * Store labels in an array and lookup with binary search.
        //  *
        //  * <p>TODO: Can we use VectorAPI to speed up the lookup? we can check 64 labels once on AVX512!
        //  */
        //
        /// <summary>
        /// <para>
        /// Store labels in an array and lookup with binary search.
        /// </para>
        /// <para>
        /// TODO: Can we use VectorAPI to speed up the lookup? we can check 64 labels once on AVX512!
        /// </para>
        /// </summary>
        ARRAY = 1,
        // /**
        //  * Store labels that not existing within the range. E.g. store 10(max label) and 3, 5(absent
        //  * label) for [1, 2, 4, 6, 7, 8, 9, 10].
        //  *
        //  * <p>TODO: Can we use VectorAPI to speed up the lookup? we can check 64 labels once on AVX512!
        //  */
        /// <summary>
        /// <para>
        /// Store labels that not existing within the range. E.g. store 10(max label) and 3, 5(absent
        /// label) for [1, 2, 4, 6, 7, 8, 9, 10].
        /// </para>
        /// <para>
        /// TODO: Can we use VectorAPI to speed up the lookup? we can check 64 labels once on AVX512!
        /// </para>
        /// </summary>
        REVERSE_ARRAY = 0
        // --------------------
        // TODO enum body members
        // static ChildSaveStrategy choose(int minLabel, int maxLabel, int labelCnt) {
        //     ChildSaveStrategy childSaveStrategy = null;
        //     int strategyBytes = int.MaxValue;
        //     for (ChildSaveStrategy strategy : ChildSaveStrategy.STRATEGIES_IN_PRIORITY_ORDER) {
        //         int strategyCost = strategy.needBytes(minLabel, maxLabel, labelCnt);
        //         if (strategyCost < strategyBytes) {
        //             childSaveStrategy = strategy;
        //             strategyBytes = strategyCost;
        //         }
        //     }
        //     assert childSaveStrategy != null;
        //     assert strategyBytes > 0 && strategyBytes <= 32;
        //     return childSaveStrategy;
        // }
        // --------------------
    }

    /// <summary>
    /// Used for tests only.
    /// </summary>
    internal virtual void Visit(Action<BytesRef, Output> consumer)
    {
        if (emptyOutput != null)
        {
            consumer.Accept(new BytesRef(), emptyOutput);
        }

        try
        {
            EntryIterator iter = new EntryIterator(this);
            while (iter.HasNext())
            {
                iter.ReadHeader();
                iter.ReadBody();
                consumer.Accept(new BytesRef(ArrayUtil.CopyOfSubArray(iter.key, 0, iter.keyLen)), iter.output);
            }
        }
        catch (IOException e)
        {
            throw new IOException("should not happen on in-memory buffer", e);
        }
    }
}

public static class ChildSaveStrategyUtils
{
    private static ChildSaveStrategy[] STRATEGIES_IN_PRIORITY_ORDER = new ChildSaveStrategy[] { ChildSaveStrategy.BITS, ChildSaveStrategy.ARRAY, ChildSaveStrategy.REVERSE_ARRAY };
    private static ChildSaveStrategy?[] STRATEGIES_BY_CODE;
    static ChildSaveStrategyUtils()
    {
        ChildSaveStrategy[] vals = Enum.GetValues<ChildSaveStrategy>();
        STRATEGIES_BY_CODE = new ChildSaveStrategy?[vals.Length];
        foreach (ChildSaveStrategy strategy in vals)
        {
            if (Asserts.Enabled && !(STRATEGIES_BY_CODE[(int)strategy] == null))
                throw new InvalidOperationException("STRATEGIES_BY_CODE[strategy.code] == null");
            STRATEGIES_BY_CODE[(int)strategy] = strategy;
        }
    }

    internal static int NeedBytes(this ChildSaveStrategy strat, int minLabel, int maxLabel, int labelCnt)
    {
        switch (strat)
        {
            case ChildSaveStrategy.BITS:
                {
                    int byteDistance = maxLabel - minLabel + 1;
                    return (byteDistance + 7) >>> 3;
                }
            case ChildSaveStrategy.ARRAY:
                return labelCnt - 1;
            case ChildSaveStrategy.REVERSE_ARRAY:
                {
                    int byteDistance = maxLabel - minLabel + 1;
                    return byteDistance - labelCnt + 1;
                }
            default:
                throw new NotImplementedException();
        }
    }

    internal static void Save(this ChildSaveStrategy strat, int[] childLabels, int labelCnt, int strategyBytes, IndexOutput output)
    {
        switch (strat)
        {
            case ChildSaveStrategy.BITS:
                {
                    byte presenceBits = 1;
                    int presenceIndex = 0;
                    int previousLabel = childLabels[0];
                    for (int i = 1; i < labelCnt; i++)
                    {
                        int label = childLabels[i];
                        if (Asserts.Enabled && !(label > previousLabel))
                            throw new InvalidOperationException("label > previousLabel");
                        presenceIndex += label - previousLabel;
                        while (presenceIndex >= (sizeof(byte) * 8))
                        {
                            output.WriteByte(presenceBits);
                            presenceBits = 0;
                            presenceIndex -= (sizeof(byte) * 8);
                        }
                        presenceBits |= unchecked((byte)(1 << presenceIndex));
                        previousLabel = label;
                    }
                    output.WriteByte(presenceBits);
                }
                break;
            case ChildSaveStrategy.ARRAY:
                for (int i = 1; i < labelCnt; i++)
                {
                    output.WriteByte((byte)childLabels[i]);
                }
                break;
            case ChildSaveStrategy.REVERSE_ARRAY:
                {
                    output.WriteByte((byte)childLabels[labelCnt - 1]);
                    int lastLabel = childLabels[0];
                    for (int i = 1; i < labelCnt; i++)
                    {
                        while (++lastLabel < childLabels[i])
                        {
                            output.WriteByte((byte)lastLabel);
                        }
                    }
                }
                break;
            default:
                throw new NotImplementedException();
        }
    }

    internal static int Lookup(this ChildSaveStrategy strat, int targetLabel, IRandomAccessInput @in, long offset, int strategyBytes, int minLabel)
    {
        switch (strat)
        {
            case ChildSaveStrategy.BITS:
                {
                    int bitIndex = targetLabel - minLabel;
                    if (bitIndex >= (strategyBytes << 3))
                    {
                        return -1;
                    }
                    int wordIndex = bitIndex >>> 6;
                    long wordFp = offset + (wordIndex << 3);
                    long word = @in.ReadLong(wordFp);
                    long mask = 1L << bitIndex;
                    if ((word & mask) == 0)
                    {
                        return -1;
                    }
                    int pos = 0;
                    for (long fp = offset; fp < wordFp; fp += 8L)
                    {
                        pos += LongUtils.BitCount(@in.ReadLong(fp));
                    }
                    pos += LongUtils.BitCount(word & (mask - 1));
                    return pos;
                }
            case ChildSaveStrategy.ARRAY:
                {
                    int low = 0;
                    int high = strategyBytes - 1;
                    while (low <= high)
                    {
                        int mid = (low + high) >>> 1;
                        int midLabel = @in.ReadByte(offset + mid) & 0xFF;
                        if (midLabel < targetLabel)
                        {
                            low = mid + 1;
                        }
                        else if (midLabel > targetLabel)
                        {
                            high = mid - 1;
                        }
                        else
                        {
                            return mid + 1;
                        }
                    }
                    return -1;
                }
            case ChildSaveStrategy.REVERSE_ARRAY:
                {
                    int maxLabel = @in.ReadByte(offset++) & 0xFF;
                    if (targetLabel >= maxLabel)
                    {
                        return targetLabel == maxLabel ? maxLabel - minLabel - strategyBytes + 1 : -1;
                    }
                    if (strategyBytes == 1)
                    {
                        return targetLabel - minLabel;
                    }
                    int low = 0;
                    int high = strategyBytes - 2;
                    while (low <= high)
                    {
                        int mid = (low + high) >>> 1;
                        int midLabel = @in.ReadByte(offset + mid) & 0xFF;
                        if (midLabel < targetLabel)
                        {
                            low = mid + 1;
                        }
                        else if (midLabel > targetLabel)
                        {
                            high = mid - 1;
                        }
                        else
                        {
                            return -1;
                        }
                    }
                    return targetLabel - minLabel - low;
                }
            default:
                throw new NotImplementedException();
        }
    }

    internal static ChildSaveStrategy ByCode(int code)
    {
        return STRATEGIES_BY_CODE[code].Value;
    }

    internal static ChildSaveStrategy? Choose(int minLabel, int maxLabel, int labelCnt)
    {
        ChildSaveStrategy? childSaveStrategy = null;
        int strategyBytes = int.MaxValue;
        foreach (ChildSaveStrategy strategy in STRATEGIES_IN_PRIORITY_ORDER)
        {
            int strategyCost = strategy.NeedBytes(minLabel, maxLabel, labelCnt);
            if (strategyCost < strategyBytes)
            {
                childSaveStrategy = strategy;
                strategyBytes = strategyCost;
            }
        }
        if (Asserts.Enabled && !(childSaveStrategy != null))
            throw new InvalidOperationException("childSaveStrategy != null");
        if (Asserts.Enabled && !(strategyBytes > 0 && strategyBytes <= 32))
            throw new InvalidOperationException("strategyBytes > 0 && strategyBytes <= 32");

        return childSaveStrategy;
    }
}
