using Lucene.Store;

namespace Lucene.Codecs.Lucene103.BlockTree;

internal class TrieReader
{
    private static readonly long NoOutput = -1;
    private static readonly long NoFloorData = -1;
    private static readonly long[] BytesMinus1Mask = new long[]
    {
        0xFFL,
        0xFFFFL,
        0xFFFFFFL,
        0xFFFFFFFFL,
        0xFFFFFFFFFFL,
        0xFFFFFFFFFFFFL,
        0xFFFFFFFFFFFFFFL,
        unchecked((long)0xFFFFFFFFFFFFFFFFL)
    };
    internal class Node
    {
        // single child
        internal long childDeltaFp;
        // multi children
        internal long strategyFp;
        internal int childSaveStrategy;
        internal int strategyBytes;
        internal int childrenDeltaFpBytes;
        // common
        internal int sign;
        internal long fp;
        internal int minChildrenLabel;
        internal int label;
        internal long outputFp;
        internal bool hasTerms;
        internal long floorDataFp;
        internal virtual bool HasOutput => outputFp != NoOutput;

        internal virtual bool IsFloor => floorDataFp != NoFloorData;

        internal virtual IndexInput FloorData(TrieReader r)
        {
            if (Asserts.Enabled && !IsFloor)
                throw new InvalidOperationException("IsFloor()");
            r.input.Seek(floorDataFp);
            return r.input;
        }
    }

    internal readonly IRandomAccessInput access;
    internal readonly IndexInput input;
    internal readonly Node root;
    internal TrieReader(IndexInput input, long rootFP)
    {
        // a mapped input answers both ways, without a second object
        this.access = input is MemorySegmentIndexInput mapped ? mapped : input.GetRandomAccessSlice(0, input.Length);
        this.input = input;
        this.root = new Node();
        Load(root, rootFP);
    }

    private void Load(Node node, long fp)
    {
        node.fp = fp;
        long termFlagsLong = access.ReadLong(fp);
        int termFlags = (int)termFlagsLong;
        int sign = node.sign = termFlags & 0x03;
        if (sign == TrieBuilder.SignNoChildren)
        {
            LoadLeafNode(fp, termFlags, termFlagsLong, node);
        }
        else if (sign == TrieBuilder.SignMultiChildren)
        {
            LoadMultiChildrenNode(fp, termFlags, termFlagsLong, node);
        }
        else
        {
            LoadSingleChildNode(fp, sign, termFlags, termFlagsLong, node);
        }
    }

    private void LoadLeafNode(long fp, int term, long termLong, Node node)
    {
        int fpBytesMinus1 = (term >>> 2) & 0x07;
        if (fpBytesMinus1 <= 6)
        {
            node.outputFp = (termLong >>> 8) & BytesMinus1Mask[fpBytesMinus1];
        }
        else
        {
            node.outputFp = access.ReadLong(fp + 1);
        }

        node.hasTerms = (term & TrieBuilder.LeafNodeHasTerms) != 0;
        if ((term & TrieBuilder.LeafNodeHasFloor) != 0)
        {
            // has floor
            node.floorDataFp = fp + 2 + fpBytesMinus1;
        }
        else
        {
            node.floorDataFp = NoFloorData;
        }
    }

    private void LoadSingleChildNode(long fp, int sign, int term, long termLong, Node node)
    {
        int childDeltaFpBytesMinus1 = (term >>> 2) & 0x07;
        long l = childDeltaFpBytesMinus1 <= 5 ? termLong >>> 16 : access.ReadLong(fp + 2);
        node.childDeltaFp = l & BytesMinus1Mask[childDeltaFpBytesMinus1];
        node.minChildrenLabel = (term >>> 8) & 0xFF;
        if (sign == TrieBuilder.SignSingleChildWithoutOutput)
        {
            node.outputFp = NoOutput;
        }
        else
        {
            // has output
            if (Asserts.Enabled && !(sign == TrieBuilder.SignSingleChildWithOutput))
                throw new InvalidOperationException("sign==TrieBuilder.SIGN_SINGLE_CHILD_WITH_OUTPUT");
            int encodedOutputFpBytesMinus1 = (term >>> 5) & 0x07;
            long offset = fp + childDeltaFpBytesMinus1 + 3;
            long encodedFp = access.ReadLong(offset) & BytesMinus1Mask[encodedOutputFpBytesMinus1];
            node.outputFp = encodedFp >>> 2;
            node.hasTerms = (encodedFp & TrieBuilder.NonLeafNodeHasTerms) != 0;
            if ((encodedFp & TrieBuilder.NonLeafNodeHasFloor) != 0)
            {
                // has floor
                node.floorDataFp = offset + encodedOutputFpBytesMinus1 + 1;
            }
            else
            {
                node.floorDataFp = NoFloorData;
            }
        }
    }

    private void LoadMultiChildrenNode(long fp, int term, long termLong, Node node)
    {
        node.childrenDeltaFpBytes = ((term >>> 2) & 0x07) + 1;
        node.childSaveStrategy = (term >>> 9) & 0x03;
        node.strategyBytes = ((term >>> 11) & 0x1F) + 1;
        node.minChildrenLabel = (term >>> 16) & 0xFF;
        if ((term & 0x20) != 0)
        {
            // has output
            int encodedOutputFpBytesMinus1 = (term >>> 6) & 0x07;
            long l = encodedOutputFpBytesMinus1 <= 4 ? termLong >>> 24 : access.ReadLong(fp + 3);
            long encodedFp = l & BytesMinus1Mask[encodedOutputFpBytesMinus1];
            node.outputFp = encodedFp >>> 2;
            node.hasTerms = (encodedFp & TrieBuilder.NonLeafNodeHasTerms) != 0;
            if ((encodedFp & TrieBuilder.NonLeafNodeHasFloor) != 0)
            {
                // has floor
                long offset = fp + 4 + encodedOutputFpBytesMinus1;
                long childrenNum = (access.ReadByte(offset) & 0xFFL) + 1L;
                node.strategyFp = offset + 1L;
                node.floorDataFp = node.strategyFp + node.strategyBytes + childrenNum * node.childrenDeltaFpBytes;
            }
            else
            {
                node.floorDataFp = NoFloorData;
                node.strategyFp = fp + 4 + encodedOutputFpBytesMinus1;
            }
        }
        else
        {
            node.outputFp = NoOutput;
            node.strategyFp = fp + 3;
        }
    }

    /// <summary>
    /// Overwrite (and return) the incoming Node child, or null if the targetLabel was not found.
    /// </summary>
    internal virtual Node LookupChild(int targetLabel, Node parent, Node child)
    {
        int sign = parent.sign;
        if (sign == TrieBuilder.SignNoChildren)
        {
            return null;
        }

        if (sign != TrieBuilder.SignMultiChildren)
        {
            // single child
            if (targetLabel != parent.minChildrenLabel)
            {
                return null;
            }

            child.label = targetLabel;
            Load(child, parent.fp - parent.childDeltaFp);
            return child;
        }

        long strategyBytesStartFp = parent.strategyFp;
        int minLabel = parent.minChildrenLabel;
        int strategyBytes = parent.strategyBytes;
        int position = -1;
        if (targetLabel == minLabel)
        {
            position = 0;
        }
        else if (targetLabel > minLabel)
        {
            position = ChildSaveStrategyExtensions.ByCode(parent.childSaveStrategy).Lookup(targetLabel, access, strategyBytesStartFp, strategyBytes, minLabel);
        }

        if (position < 0)
        {
            return null;
        }

        int bytesPerEntry = parent.childrenDeltaFpBytes;
        long pos = strategyBytesStartFp + strategyBytes + (long)bytesPerEntry * position;
        long fp = parent.fp - (access.ReadLong(pos) & BytesMinus1Mask[bytesPerEntry - 1]);
        child.label = targetLabel;
        Load(child, fp);
        return child;
    }
}
