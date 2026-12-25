using Lucene.Store;
using static Lucene.Util.Fst.FST;

namespace Lucene.Util.Fst;

/// <summary>
/// <para>
/// Builds a minimal FST (maps an IntsRef term to an arbitrary output) from pre-sorted terms with
/// outputs. The FST becomes an FSA if you use NoOutputs. The FST is written on-the-fly into a
/// compact serialized format byte array, which can be saved to / loaded from a Directory or used
/// directly for traversal. The FST is always finite (no cycles).
/// </para>
/// <para>
/// NOTE: The algorithm is described at
/// http://citeseerx.ist.psu.edu/viewdoc/summary?doi=10.1.1.24.3698
/// </para>
/// <para>
/// The parameterized type T is the output type. See the subclasses of <see cref="Outputs{T}"/>.
/// </para>
/// <para>
/// FSTs larger than 2.1GB are now possible (as of Lucene 4.2). FSTs containing more than 2.1B
/// nodes are also now possible, however they cannot be packed.
/// </para>
/// <para>
/// It now supports 3 different workflows:
/// </para>
/// <para>
/// - Build FST and use it immediately entirely in RAM and then discard it
/// </para>
/// <para>
/// - Build FST and use it immediately entirely in RAM and also save it to other DataOutput, and
/// load it later and use it
/// </para>
/// <para>
/// - Build FST but stream it immediately to disk (except the FSTMetaData, to be saved at the
/// end). In order to use it, you need to construct the corresponding DataInput and use the FST
/// constructor to read it.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public partial class FSTCompiler<T>
{
    internal static readonly float DIRECT_ADDRESSING_MAX_OVERSIZING_FACTOR = 1F;
    // 0 => only root node.
    /// <seealso cref="ShouldExpandNodeWithFixedLengthArcs"/>
    internal static readonly int FIXED_LENGTH_ARC_SHALLOW_DEPTH = 3;
    /// <seealso cref="ShouldExpandNodeWithFixedLengthArcs"/>
    internal static readonly int FIXED_LENGTH_ARC_SHALLOW_NUM_ARCS = 5;
    /// <seealso cref="ShouldExpandNodeWithFixedLengthArcs"/>
    internal static readonly int FIXED_LENGTH_ARC_DEEP_NUM_ARCS = 10;
    /// <summary>
    /// Maximum oversizing factor allowed for direct addressing compared to binary search when
    /// expansion credits allow the oversizing. This factor prevents expansions that are obviously too
    /// costly even if there are sufficient credits.
    /// </summary>
    /// <seealso cref="ShouldExpandNodeWithDirectAddressing"/>
    internal static readonly float DIRECT_ADDRESSING_MAX_OVERSIZE_WITH_CREDIT_FACTOR = 1.66F;
    // a FSTReader used when a non-FSTReader DataOutput is configured.
    // it will throw exceptions if attempt to call getReverseBytesReader() or writeTo(DataOutput)
    private static readonly IFSTReader NULL_FST_READER = new NullFSTReader();
    private readonly FSTSuffixNodeCache<T> suffixDedupCache;
    // a temporary FST used during building for FSTSuffixNodeCache cache
    internal readonly FST<T> fst;
    private readonly T NO_OUTPUT;
    private readonly IntsRefBuilder lastInput = new IntsRefBuilder();
    // indicates whether we are not yet to write the padding byte
    private bool paddingBytePending;
    // NOTE: cutting this over to ArrayList instead loses ~6%
    // in build performance on 9.8M Wikipedia terms; so we
    // left this as an array:
    // current "frontier"
    private UnCompiledNode<T>[] frontier;
    // Used for the BIT_TARGET_NEXT optimization (whereby
    // instead of storing the address of the target node for
    // a given arc, we mark a single bit noting that the next
    // node in the byte[] is the target node):
    internal long lastFrozenNode;
    // Reused temporarily while building the FST:
    const int initialArcLen = 4;
    internal int[] numBytesPerArc = new int[initialArcLen];
    internal int[] numLabelBytesPerArc = new int[initialArcLen];
    internal readonly FixedLengthArcsBuffer fixedLengthArcsBuffer = new FixedLengthArcsBuffer();
    internal long arcCount;
    internal long nodeCount;
    internal long binarySearchNodeCount;
    internal long directAddressingNodeCount;
    internal long continuousNodeCount;
    internal readonly bool allowFixedLengthArcs;
    internal readonly float directAddressingMaxOversizingFactor;
    internal readonly int version;
    internal long directAddressingExpansionCredit;
    // the DataOutput to stream the FST bytes to
    internal readonly DataOutput dataOutput;
    // buffer to store bytes for the one node we are currently writing
    internal readonly GrowableByteArrayDataOutput scratchBytes = new GrowableByteArrayDataOutput();
    private long numBytesWritten;
}

public partial class FSTCompiler
{
    /// <summary>
    /// Get an on-heap DataOutput that allows the FST to be read immediately after writing, and also
    /// optionally saved to an external DataOutput.
    /// </summary>
    /// <param name = "blockBits">how many bits wide to make each block of the DataOutput</param>
    /// <returns>the DataOutput</returns>
    public static DataOutput GetOnHeapReaderWriter(int blockBits)
    {
        return new ReadWriteDataOutput(blockBits);
    }
}

public partial class FSTCompiler<T> : FSTCompiler
{
    internal FSTCompiler(FST.InputType inputType, double suffixRAMLimitMB, Outputs<T> outputs, bool allowFixedLengthArcs, DataOutput dataOutput, float directAddressingMaxOversizingFactor, int version)
    {
        this.allowFixedLengthArcs = allowFixedLengthArcs;
        this.directAddressingMaxOversizingFactor = directAddressingMaxOversizingFactor;
        this.version = version;
        // pad: ensure no node gets address 0 which is reserved to mean
        // the stop state w/ no arcs. the actual byte will be written lazily
        numBytesWritten++;
        paddingBytePending = true;
        this.dataOutput = dataOutput;
        fst = new FST<T>(new FST.FSTMetadata<T>(inputType, outputs, default(T), -1, version, 0), NULL_FST_READER);
        if (suffixRAMLimitMB < 0)
        {
            throw new ArgumentException("ramLimitMB must be >= 0; got: " + suffixRAMLimitMB);
        }
        else if (suffixRAMLimitMB > 0)
        {
            suffixDedupCache = new FSTSuffixNodeCache<T>(this, suffixRAMLimitMB);
        }
        else
        {
            suffixDedupCache = null;
        }

        NO_OUTPUT = outputs.GetNoOutput();
        UnCompiledNode<T>[] f = (UnCompiledNode<T>[])(new UnCompiledNode<T>[10]);
        frontier = f;
        for (int idx = 0; idx < frontier.Length; idx++)
        {
            frontier[idx] = new UnCompiledNode<T>(this, idx);
        }
    }
}

public partial class FSTCompiler
{
    /// <summary>
    /// This class is used for FST backed by non-FSTReader DataOutput. It does not allow getting the
    /// reverse BytesReader nor writing to a DataOutput.
    /// </summary>
    internal sealed class NullFSTReader : IFSTReader
    {
        public long RamBytesUsed()
        {
            return 0;
        }

        public FST.BytesReader GetReverseBytesReader()
        {
            throw new NotSupportedException("FST was not constructed with getOnHeapReaderWriter()");
        }

        public void WriteTo(DataOutput @out)
        {
            throw new NotSupportedException("FST was not constructed with getOnHeapReaderWriter()");
        }
    }
}

public partial class FSTCompiler<T> : FSTCompiler
{
    /// <summary>
    /// Get the respective <see cref="IFSTReader"/> of the <see cref="DataOutput"/>. To call this method, you need
    /// to use the default DataOutput or <c>GetOnHeapReaderWriter(int)</c>, otherwise we will throw
    /// an exception.
    /// </summary>
    /// <returns>the DataOutput as FSTReader</returns>
    /// <exception cref="InvalidOperationException">if the DataOutput does not implement FSTReader</exception>
    public virtual IFSTReader GetFSTReader()
    {
        if (dataOutput is IFSTReader fstReader)
        {
            return fstReader;
        }

        throw new InvalidOperationException("The DataOutput must implement FSTReader, but got " + dataOutput);
    }
}

public partial class FSTCompiler
{
    /// <summary>
    /// <para>
    /// Fluent-style constructor for FST <c>FSTCompiler</c>.
    /// </para>
    /// <para>
    /// Creates an FST/FSA builder with all the possible tuning and construction tweaks. Read
    /// parameter documentation carefully.
    /// </para>
    /// </summary>
    public class Builder<T>
        where T : class
    {
        private readonly FST.InputType inputType;
        private readonly Outputs<T> outputs;
        private double suffixRAMLimitMB = 32.0;
        private bool allowFixedLengthArcs = true;
        private DataOutput dataOutput;
        private float directAddressingMaxOversizingFactor = FSTCompiler<T>.DIRECT_ADDRESSING_MAX_OVERSIZING_FACTOR;
        private int version = FST.VERSION_CURRENT;
        /// <param name="inputType">The input type (transition labels). Can be anything from <see cref="InputType"/>
        ///     enumeration. Shorter types will consume less memory. Strings (character sequences) are
        ///     represented as <c>INPUT_TYPE.BYTE4</c> (full unicode codepoints).</param>
        /// <param name="outputs">The output type for each input sequence. Applies only if building an FST. For
        ///     FSA, use <see cref="NoOutputs.GetSingleton()"/> and <see cref="NoOutputs.GetNoOutput()"/> as the
        ///     singleton output object.</param>
        public Builder(FST.InputType inputType, Outputs<T> outputs)
        {
            this.inputType = inputType;
            this.outputs = outputs;
        }

        /// <summary>
        /// <para>
        /// The approximate maximum amount of RAM (in MB) to use holding the suffix cache, which enables
        /// the FST to share common suffixes. Pass <c>double.POSITIVE_INFINITY</c> to keep all suffixes
        /// and create an exactly minimal FST. In this case, the amount of RAM actually used will be
        /// bounded by the number of unique suffixes. If you pass a value smaller than the builder would
        /// use, the least recently used suffixes will be discarded, thus reducing suffix sharing and
        /// creating a non-minimal FST. In this case, the larger the limit, the closer the FST will be to
        /// its true minimal size, with diminishing returns as you increase the limit. Pass <c>0</c> to
        /// disable suffix sharing entirely, but note that the resulting FST can be substantially larger
        /// than the minimal FST.
        /// </para>
        /// <para>
        /// Note that this is not a precise limit. The current implementation uses hash tables to map
        /// the suffixes, and approximates the rough overhead (unused slots) in the hash table.
        /// </para>
        /// <para>
        /// Default = <c>32.0</c> MB.
        /// </para>
        /// </summary>
        public virtual Builder<T> SuffixRAMLimitMB(double mb)
        {
            if (mb < 0)
            {
                throw new ArgumentException("suffixRAMLimitMB must be >= 0; got: " + mb);
            }

            this.suffixRAMLimitMB = mb;
            return this;
        }

        /// <summary>
        /// <para>
        /// Pass <c>false</c> to disable the fixed length arc optimization (binary search or direct
        /// addressing) while building the FST; this will make the resulting FST smaller but slower to
        /// traverse.
        /// </para>
        /// <para>
        /// Default = <c>true</c>.
        /// </para>
        /// </summary>
        public virtual Builder<T> AllowFixedLengthArcs(bool allowFixedLengthArcs)
        {
            this.allowFixedLengthArcs = allowFixedLengthArcs;
            return this;
        }

        /// <summary>
        /// <para>
        /// Set the <see cref="Lucene.Store.DataOutput"/> which is used for low-level writing of FST. If you want the FST to
        /// be immediately readable, you need to use <c>FSTCompiler.GetOnHeapReaderWriter(int)</c>.
        /// </para>
        /// <para>
        /// Otherwise you need to construct the corresponding <c>lucene.store.DataInput</c> and use the FST constructor to read it.
        /// </para>
        /// </summary>
        /// <param name="dataOutput">the DataOutput</param>
        /// <returns>this builder</returns>
        /// <remarks>See <c>FSTCompiler.GetOnHeapReaderWriter(int)</c></remarks>
        public virtual Builder<T> DataOutput(DataOutput dataOutput)
        {
            this.dataOutput = Objects.RequireNonNull(dataOutput, "DataOutput cannot be null");
            return this;
        }

        /// <summary>
        /// <para>
        /// Overrides the default the maximum oversizing of fixed array allowed to enable direct
        /// addressing of arcs instead of binary search.
        /// </para>
        /// <para>
        /// Setting this factor to a negative value (e.g. -1) effectively disables direct addressing,
        /// only binary search nodes will be created.
        /// </para>
        /// <para>
        /// This factor does not determine whether to encode a node with a list of variable length
        /// arcs or with fixed length arcs. It only determines the effective encoding of a node that is
        /// already known to be encoded with fixed length arcs.
        /// </para>
        /// <para>
        /// Default = 1.
        /// </para>
        /// </summary>
        public virtual Builder<T> DirectAddressingMaxOversizingFactor(float factor)
        {
            this.directAddressingMaxOversizingFactor = factor;
            return this;
        }

        /// <summary>
        /// Expert: Set the codec version. *
        /// </summary>
        public virtual Builder<T> SetVersion(int version)
        {
            if (version < FST.VERSION_90 || version > FST.VERSION_CURRENT)
            {
                throw new ArgumentException("Expected version in range [" + FST.VERSION_90 + ", " + FST.VERSION_CURRENT + "], got " + version);
            }

            this.version = version;
            return this;
        }

        /// <summary>
        /// Creates a new <c>FSTCompiler</c>.
        /// </summary>
        public virtual FSTCompiler<T> Build()
        {
            // create a default DataOutput if not specified
            if (dataOutput == null)
            {
                dataOutput = GetOnHeapReaderWriter(15);
            }

            return new FSTCompiler<T>(inputType, suffixRAMLimitMB, outputs, allowFixedLengthArcs, dataOutput, directAddressingMaxOversizingFactor, version);
        }
    }
}

public partial class FSTCompiler<T> : FSTCompiler
    where T : class
{
    public virtual float GetDirectAddressingMaxOversizingFactor()
    {
        return directAddressingMaxOversizingFactor;
    }

    public virtual long GetNodeCount()
    {
        // 1+ in order to count the -1 implicit final node
        return 1 + nodeCount;
    }

    public virtual long GetArcCount()
    {
        return arcCount;
    }

    private CompiledNode CompileNode(UnCompiledNode<T> nodeIn)
    {
        long node;
        long bytesPosStart = numBytesWritten;
        if (suffixDedupCache != null)
        {
            if (nodeIn.numArcs == 0)
            {
                node = AddNode(nodeIn);
                lastFrozenNode = node;
            }
            else
            {
                node = suffixDedupCache.Add(nodeIn);
            }
        }
        else
        {
            node = AddNode(nodeIn);
        }

        if (Asserts.Enabled && !(node != -2))
            throw new InvalidOperationException("node!=-2");
        long bytesPosEnd = numBytesWritten;
        if (bytesPosEnd != bytesPosStart)
        {
            // The FST added a new node:
            if (Asserts.Enabled && !(bytesPosEnd > bytesPosStart))
                throw new InvalidOperationException("bytesPosEnd>bytesPosStart");
            lastFrozenNode = node;
        }

        nodeIn.Clear();
        CompiledNode fn = new CompiledNode();
        fn.node = node;
        return fn;
    }

    // serializes new node by appending its bytes to the end
    // of the current byte[]
    internal virtual long AddNode(FSTCompiler<T>.UnCompiledNode<T> nodeIn)
    {
        // System.out.println("FST.addNode pos=" + bytes.getPosition() + " numArcs=" + nodeIn.numArcs);
        if (nodeIn.numArcs == 0)
        {
            if (nodeIn.isFinal)
            {
                return FST.FINAL_END_NODE;
            }
            else
            {
                return FST.NON_FINAL_END_NODE;
            }
        }

        // reset the scratch writer to prepare for new write
        scratchBytes.SetPosition(0);
        bool doFixedLengthArcs = ShouldExpandNodeWithFixedLengthArcs(nodeIn);
        if (doFixedLengthArcs)
        {
            // System.out.println("  fixed length arcs");
            if (numBytesPerArc.Length < nodeIn.numArcs)
            {
                numBytesPerArc = new int[ArrayUtil.Oversize(nodeIn.numArcs, sizeof(int))];
                numLabelBytesPerArc = new int[numBytesPerArc.Length];
            }
        }

        arcCount += nodeIn.numArcs;
        int lastArc = nodeIn.numArcs - 1;
        long lastArcStart = 0;
        int maxBytesPerArc = 0;
        int maxBytesPerArcWithoutLabel = 0;
        for (int arcIdx = 0; arcIdx < nodeIn.numArcs; arcIdx++)
        {
            FSTCompiler<T>.Arc<T> arc = nodeIn.arcs[arcIdx];
            FSTCompiler<T>.CompiledNode target = (FSTCompiler<T>.CompiledNode)arc.target;
            int flags = 0;
            if (arcIdx == lastArc)
            {
                flags += BIT_LAST_ARC;
            }

            if (lastFrozenNode == target.node && !doFixedLengthArcs)
            {
                // TODO: for better perf (but more RAM used) we
                // could avoid this except when arc is "near" the
                // last arc:
                flags += BIT_TARGET_NEXT;
            }

            if (arc.isFinal)
            {
                flags += BIT_FINAL_ARC;
                if (arc.nextFinalOutput != NO_OUTPUT)
                {
                    flags += BIT_ARC_HAS_FINAL_OUTPUT;
                }
            }
            else
            {
                if (Asserts.Enabled && !(arc.nextFinalOutput == NO_OUTPUT))
                    throw new InvalidOperationException("arc.nextFinalOutput==NO_OUTPUT");
            }

            bool targetHasArcs = target.node > 0;
            if (!targetHasArcs)
            {
                flags += BIT_STOP_NODE;
            }

            if (arc.output != NO_OUTPUT)
            {
                flags += BIT_ARC_HAS_OUTPUT;
            }

            scratchBytes.WriteByte((byte)flags);
            long labelStart = scratchBytes.GetPosition();
            WriteLabel(scratchBytes, arc.label);
            int numLabelBytes = (int)(scratchBytes.GetPosition() - labelStart);
            if (arc.output != NO_OUTPUT)
            {
                fst.outputs.Write(arc.output, scratchBytes); // System.out.println("    write output");
            }

            if (arc.nextFinalOutput != NO_OUTPUT)
            {
                // System.out.println("    write final output");
                fst.outputs.WriteFinalOutput(arc.nextFinalOutput, scratchBytes);
            }

            if (targetHasArcs && (flags & BIT_TARGET_NEXT) == 0)
            {
                if (Asserts.Enabled && !(target.node > 0))
                    throw new InvalidOperationException("target.node>0");
                // System.out.println("    write target");
                scratchBytes.WriteVLong(target.node);
            }

            // just write the arcs "like normal" on first pass, but record how many bytes each one took
            // and max byte size:
            if (doFixedLengthArcs)
            {
                int numArcBytes = (int)(scratchBytes.GetPosition() - lastArcStart);
                numBytesPerArc[arcIdx] = numArcBytes;
                numLabelBytesPerArc[arcIdx] = numLabelBytes;
                lastArcStart = scratchBytes.GetPosition();
                maxBytesPerArc = Math.Max(maxBytesPerArc, numArcBytes);
                maxBytesPerArcWithoutLabel = Math.Max(maxBytesPerArcWithoutLabel, numArcBytes - numLabelBytes); // System.out.println("    arcBytes=" + numArcBytes + " labelBytes=" + numLabelBytes);
            }
        }

        if (doFixedLengthArcs)
        {
            if (Asserts.Enabled && !(maxBytesPerArc > 0))
                throw new InvalidOperationException("maxBytesPerArc>0");
            int labelRange = nodeIn.arcs[nodeIn.numArcs - 1].label - nodeIn.arcs[0].label + 1;
            if (Asserts.Enabled && !(labelRange > 0))
                throw new InvalidOperationException("labelRange>0");
            bool continuousLabel = labelRange == nodeIn.numArcs;
            if (continuousLabel && version >= FST.VERSION_CONTINUOUS_ARCS)
            {
                WriteNodeForDirectAddressingOrContinuous(nodeIn, maxBytesPerArcWithoutLabel, labelRange, true);
                continuousNodeCount++;
            }
            else if (ShouldExpandNodeWithDirectAddressing(nodeIn, maxBytesPerArc, maxBytesPerArcWithoutLabel, labelRange))
            {
                WriteNodeForDirectAddressingOrContinuous(nodeIn, maxBytesPerArcWithoutLabel, labelRange, false);
                directAddressingNodeCount++;
            }
            else
            {
                WriteNodeForBinarySearch(nodeIn, maxBytesPerArc);
                binarySearchNodeCount++;
            }
        }

        ReverseScratchBytes();
        // write the padding byte if needed
        if (paddingBytePending)
        {
            WritePaddingByte();
        }

        scratchBytes.WriteTo(dataOutput);
        numBytesWritten += scratchBytes.GetPosition();
        nodeCount++;
        return numBytesWritten - 1;
    }

    /// <summary>
    /// Write the padding byte, ensure no node gets address 0 which is reserved to mean the stop state
    /// w/ no arcs
    /// </summary>
    private void WritePaddingByte()
    {
        if (Asserts.Enabled && !paddingBytePending)
            throw new InvalidOperationException("paddingBytePending");
        dataOutput.WriteByte((byte)0);
        paddingBytePending = false;
    }

    private void WriteLabel(DataOutput @out, int v)
    {
        if (Asserts.Enabled && !(v >= 0))
            throw new InvalidOperationException("v=" + v);
        if (fst.metadata.inputType == FST.InputType.BYTE1)
        {
            if (Asserts.Enabled && !(v <= 255))
                throw new InvalidOperationException("v=" + v);
            @out.WriteByte((byte)v);
        }
        else if (fst.metadata.inputType == FST.InputType.BYTE2)
        {
            if (Asserts.Enabled && !(v <= 65535))
                throw new InvalidOperationException("v=" + v);
            @out.WriteShort((short)v);
        }
        else
        {
            @out.WriteVInt(v);
        }
    }

    /// <summary>
    /// <para>
    /// Returns whether the given node should be expanded with fixed length arcs. Nodes will be
    /// expanded depending on their depth (distance from the root node) and their number of arcs.
    /// </para>
    /// <para>
    /// Nodes with fixed length arcs use more space, because they encode all arcs with a fixed
    /// number of bytes, but they allow either binary search or direct addressing on the arcs (instead
    /// of linear scan) on lookup by arc label.
    /// </para>
    /// </summary>
    private bool ShouldExpandNodeWithFixedLengthArcs(FSTCompiler<T>.UnCompiledNode<T> node)
    {
        return allowFixedLengthArcs && ((node.depth <= FIXED_LENGTH_ARC_SHALLOW_DEPTH && node.numArcs >= FIXED_LENGTH_ARC_SHALLOW_NUM_ARCS) || node.numArcs >= FIXED_LENGTH_ARC_DEEP_NUM_ARCS);
    }

    /// <summary>
    /// <para>
    /// Returns whether the given node should be expanded with direct addressing instead of binary
    /// search.
    /// </para>
    /// <para>
    /// Prefer direct addressing for performance if it does not oversize binary search byte size too
    /// much, so that the arcs can be directly addressed by label.
    /// </para>
    /// </summary>
    /// <remarks>See <c>FSTCompiler.GetDirectAddressingMaxOversizingFactor()</c></remarks>
    private bool ShouldExpandNodeWithDirectAddressing(FSTCompiler<T>.UnCompiledNode<T> nodeIn, int numBytesPerArc, int maxBytesPerArcWithoutLabel, int labelRange)
    {
        // Anticipate precisely the size of the encodings.
        int sizeForBinarySearch = numBytesPerArc * nodeIn.numArcs;
        int sizeForDirectAddressing = FST.GetNumPresenceBytes(labelRange) + numLabelBytesPerArc[0] + maxBytesPerArcWithoutLabel * nodeIn.numArcs;
        // Determine the allowed oversize compared to binary search.
        // This is defined by a parameter of FST Builder (default 1: no oversize).
        int allowedOversize = (int)(sizeForBinarySearch * GetDirectAddressingMaxOversizingFactor());
        int expansionCost = sizeForDirectAddressing - allowedOversize;
        // Select direct addressing if either:
        // - Direct addressing size is smaller than binary search.
        //   In this case, increment the credit by the reduced size (to use it later).
        // - Direct addressing size is larger than binary search, but the positive credit allows the
        // oversizing.
        //   In this case, decrement the credit by the oversize.
        // In addition, do not try to oversize to a clearly too large node size
        // (this is the DIRECT_ADDRESSING_MAX_OVERSIZE_WITH_CREDIT_FACTOR parameter).
        if (expansionCost <= 0 || (directAddressingExpansionCredit >= expansionCost && sizeForDirectAddressing <= allowedOversize * DIRECT_ADDRESSING_MAX_OVERSIZE_WITH_CREDIT_FACTOR))
        {
            directAddressingExpansionCredit -= expansionCost;
            return true;
        }

        return false;
    }

    private void WriteNodeForBinarySearch(FSTCompiler<T>.UnCompiledNode<T> nodeIn, int maxBytesPerArc)
    {
        // Build the header in a buffer.
        // It is a false/special arc which is in fact a node header with node flags followed by node
        // metadata.
        fixedLengthArcsBuffer.ResetPosition().WriteByte(FST.ARCS_FOR_BINARY_SEARCH).WriteVInt(nodeIn.numArcs).WriteVInt(maxBytesPerArc);
        int headerLen = fixedLengthArcsBuffer.GetPosition();
        // Expand the arcs in place, backwards.
        int srcPos = scratchBytes.GetPosition();
        int destPos = headerLen + nodeIn.numArcs * maxBytesPerArc;
        if (Asserts.Enabled && !(destPos >= srcPos))
            throw new InvalidOperationException("destPos>=srcPos");
        if (destPos > srcPos)
        {
            scratchBytes.SetPosition(destPos);
            for (int arcIdx = nodeIn.numArcs - 1; arcIdx >= 0; arcIdx--)
            {
                destPos -= maxBytesPerArc;
                int arcLen = numBytesPerArc[arcIdx];
                srcPos -= arcLen;
                if (srcPos != destPos)
                {
                    if (Asserts.Enabled && !(destPos > srcPos))
                        throw new InvalidOperationException("destPos=" + destPos + " srcPos=" + srcPos + " arcIdx=" + arcIdx + " maxBytesPerArc=" + maxBytesPerArc + " arcLen=" + arcLen + " nodeIn.numArcs=" + nodeIn.numArcs);
                    // copy the bytes from srcPos to destPos, essentially expanding the arc from variable
                    // length to fixed length
                    WriteScratchBytes(destPos, scratchBytes.GetBytes(), srcPos, arcLen);
                }
            }
        }

        // Finally write the header
        WriteScratchBytes(0, fixedLengthArcsBuffer.GetBytes(), 0, headerLen);
    }

    /// <summary>
    /// Reverse the scratch bytes in place. This operation does not affect scratchBytes.getPosition().
    /// </summary>
    private void ReverseScratchBytes()
    {
        int pos = scratchBytes.GetPosition();
        byte[] bytes = scratchBytes.GetBytes();
        int limit = pos / 2;
        for (int i = 0; i < limit; i++)
        {
            byte b = bytes[i];
            bytes[i] = bytes[pos - 1 - i];
            bytes[pos - 1 - i] = b;
        }
    }

    /// <summary>
    /// <para>
    /// Write bytes from a source byte[] to the scratch bytes. The written bytes must fit within what
    /// was already written in the scratch bytes.
    /// </para>
    /// <para>
    /// This operation does not affect scratchBytes.getPosition().
    /// </para>
    /// </summary>
    /// <param name="destPos">the position in the scratch bytes</param>
    /// <param name="bytes">the source byte[]</param>
    /// <param name="offset">the offset inside the source byte[]</param>
    /// <param name="length">the number of bytes to write</param>
    private void WriteScratchBytes(int destPos, byte[] bytes, int offset, int length)
    {
        if (Asserts.Enabled && !(destPos + length <= scratchBytes.GetPosition()))
            throw new InvalidOperationException("destPos+length<=scratchBytes.GetPosition()");
        Array.Copy(bytes, offset, scratchBytes.GetBytes(), destPos, length);
    }

    private void WriteNodeForDirectAddressingOrContinuous(FSTCompiler<T>.UnCompiledNode<T> nodeIn, int maxBytesPerArcWithoutLabel, int labelRange, bool continuous)
    {
        // Expand the arcs backwards in a buffer because we remove the labels.
        // So the obtained arcs might occupy less space. This is the reason why this
        // whole method is more complex.
        // Drop the label bytes since we can infer the label based on the arc index,
        // the presence bits, and the first label. Keep the first label.
        int headerMaxLen = 11;
        int numPresenceBytes = continuous ? 0 : FST.GetNumPresenceBytes(labelRange);
        int srcPos = scratchBytes.GetPosition();
        int totalArcBytes = numLabelBytesPerArc[0] + nodeIn.numArcs * maxBytesPerArcWithoutLabel;
        int bufferOffset = headerMaxLen + numPresenceBytes + totalArcBytes;
        byte[] buffer = fixedLengthArcsBuffer.EnsureCapacity(bufferOffset).GetBytes();
        // Copy the arcs to the buffer, dropping all labels except first one.
        for (int arcIdx = nodeIn.numArcs - 1; arcIdx >= 0; arcIdx--)
        {
            bufferOffset -= maxBytesPerArcWithoutLabel;
            int srcArcLen = numBytesPerArc[arcIdx];
            srcPos -= srcArcLen;
            int labelLen = numLabelBytesPerArc[arcIdx];
            // Copy the flags.
            scratchBytes.WriteTo(srcPos, buffer, bufferOffset, 1);
            // Skip the label, copy the remaining.
            int remainingArcLen = srcArcLen - 1 - labelLen;
            if (remainingArcLen != 0)
            {
                scratchBytes.WriteTo(srcPos + 1 + labelLen, buffer, bufferOffset + 1, remainingArcLen);
            }

            if (arcIdx == 0)
            {
                // Copy the label of the first arc only.
                bufferOffset -= labelLen;
                scratchBytes.WriteTo(srcPos + 1, buffer, bufferOffset, labelLen);
            }
        }

        if (Asserts.Enabled && !(bufferOffset == headerMaxLen + numPresenceBytes))
            throw new InvalidOperationException("bufferOffset==headerMaxLen+numPresenceBytes");
        // Build the header in the buffer.
        // It is a false/special arc which is in fact a node header with node flags followed by node
        // metadata.
        fixedLengthArcsBuffer.ResetPosition().WriteByte(continuous ? FST.ARCS_FOR_CONTINUOUS : FST.ARCS_FOR_DIRECT_ADDRESSING).WriteVInt(labelRange).WriteVInt(maxBytesPerArcWithoutLabel); // maxBytesPerArcWithoutLabel instead of maxBytesPerArc.
        int headerLen = fixedLengthArcsBuffer.GetPosition();
        // Write the header.
        scratchBytes.SetPosition(0);
        scratchBytes.WriteBytes(fixedLengthArcsBuffer.GetBytes(), 0, headerLen);
        // Write the presence bits
        if (continuous == false)
        {
            WritePresenceBits(nodeIn);
            if (Asserts.Enabled && !(scratchBytes.GetPosition() == headerLen + numPresenceBytes))
                throw new InvalidOperationException("scratchBytes.GetPosition()==headerLen+numPresenceBytes");
        }

        // Write the first label and the arcs.
        scratchBytes.WriteBytes(fixedLengthArcsBuffer.GetBytes(), bufferOffset, totalArcBytes);
        if (Asserts.Enabled && !(scratchBytes.GetPosition() == headerLen + numPresenceBytes + totalArcBytes))
            throw new InvalidOperationException("scratchBytes.GetPosition()==headerLen+numPresenceBytes+totalArcBytes");
    }

    private void WritePresenceBits(FSTCompiler<T>.UnCompiledNode<T> nodeIn)
    {
        // The first arc is always present.
        byte presenceBits = 1;
        int presenceIndex = 0;
        int previousLabel = nodeIn.arcs[0].label;
        for (int arcIdx = 1; arcIdx < nodeIn.numArcs; arcIdx++)
        {
            int label = nodeIn.arcs[arcIdx].label;
            if (Asserts.Enabled && !(label > previousLabel))
                throw new InvalidOperationException("label>previousLabel");
            presenceIndex += label - previousLabel;
            while (presenceIndex >= (sizeof(byte) * 8))
            {
                scratchBytes.WriteByte(presenceBits);
                presenceBits = 0;
                presenceIndex -= (sizeof(byte) * 8);
            }

            // Set the bit at presenceIndex to flag that the corresponding arc is present.
            presenceBits |= (byte)(1 << presenceIndex);
            previousLabel = label;
        }

        if (Asserts.Enabled && !(presenceIndex == (nodeIn.arcs[nodeIn.numArcs - 1].label - nodeIn.arcs[0].label) % 8))
            throw new InvalidOperationException("presenceIndex==(nodeIn.arcs[nodeIn.numArcs-1].label-nodeIn.arcs[0].label)%8");
        // The last byte is not 0.
        if (Asserts.Enabled && !(presenceBits != 0))
            throw new InvalidOperationException("presenceBits!=0");
        // The last arc is always present.
        if (Asserts.Enabled && !((presenceBits & (1 << presenceIndex)) != 0))
            throw new InvalidOperationException("(presenceBits&(1<<presenceIndex))!=0");
        scratchBytes.WriteByte(presenceBits);
    }

    private void FreezeTail(int prefixLenPlus1)
    {
        int downTo = Math.Max(1, prefixLenPlus1);
        for (int idx = lastInput.Length(); idx >= downTo; idx--)
        {
            UnCompiledNode<T> node = frontier[idx];
            int prevIdx = idx - 1;
            UnCompiledNode<T> parent = frontier[prevIdx];
            // We need use this variable rather than node.output to call replaceLast later, because
            // compileNode(node) will clear node's state.
            T nextFinalOutput = node.output;
            // If this node has no outgoing arcs, it should be final.
            if (Asserts.Enabled && !(node.numArcs != 0 || node.isFinal))
                throw new InvalidOperationException("node.numArcs!=0||node.isFinal");
            // We need use this variable rather than node.isFinal to call replaceLast later, because
            // compileNode(node) will clear node's state.
            bool isFinal = node.isFinal;
            // this node makes it and we now compile it.  first,
            // compile any targets that were previously
            // undecided:
            parent.ReplaceLast(lastInput.IntAt(prevIdx), CompileNode(node), nextFinalOutput, isFinal);
        }
    }

    /// <summary>
    /// Add the next input/output pair. The provided input must be sorted after the previous one
    /// according to <see cref="Lucene.Util.IntsRef.CompareTo"/>. It's also OK to add the same input twice in a row with
    /// different outputs, as long as <see cref="Outputs{T}"/> implements the <see cref="Outputs{T}.Merge"/> method. Note
    /// that input is fully consumed after this method is returned (so caller is free to reuse), but
    /// output is not. So if your outputs are changeable (eg <see cref="ByteSequenceOutputs"/> or <see cref="IntSequenceOutputs"/>) then you cannot reuse across calls.
    /// </summary>
    public virtual void Add(IntsRef input, T output)
    {
        // De-dup NO_OUTPUT since it must be a singleton:
        if (output.Equals(NO_OUTPUT))
        {
            output = NO_OUTPUT;
        }

        if (Asserts.Enabled && !(lastInput.Length() == 0 || input.CompareTo(lastInput.Get()) >= 0))
            throw new InvalidOperationException("inputs are added out of order lastInput=" + lastInput.Get() + " vs input=" + input);
        if (Asserts.Enabled && !ValidOutput(output))
            throw new InvalidOperationException("ValidOutput(output)");
        // System.out.println("\nadd: " + input);
        if (input.length == 0)
        {
            // empty input: only allowed as first input.  we have
            // to special case this because the packed FST
            // format cannot represent the empty input since
            // 'finalness' is stored on the incoming arc, not on
            // the node
            frontier[0].isFinal = true;
            SetEmptyOutput(output);
            return;
        }

        // compare shared prefix length
        int pos = 0;
        if (lastInput.Length() > 0)
        {
            int mismatch = Arrays.Mismatch(lastInput.Ints(), 0, lastInput.Length(), input.ints, input.offset, input.length);
            pos += mismatch == -1 ? lastInput.Length() : mismatch;
        }

        int prefixLenPlus1 = pos + 1;
        if (frontier.Length < input.length + 1)
        {
            UnCompiledNode<T>[] next = ArrayUtil.Grow(frontier, input.length + 1);
            for (int idx = frontier.Length; idx < next.Length; idx++)
            {
                next[idx] = new UnCompiledNode<T>(this, idx);
            }

            frontier = next;
        }

        // minimize/compile states from previous input's
        // orphan'd suffix
        FreezeTail(prefixLenPlus1);
        // init tail states for current input
        for (int idx = prefixLenPlus1; idx <= input.length; idx++)
        {
            frontier[idx - 1].AddArc(input.ints[input.offset + idx - 1], frontier[idx]);
        }

        UnCompiledNode<T> lastNode = frontier[input.length];
        if (lastInput.Length() != input.length || prefixLenPlus1 != input.length + 1)
        {
            lastNode.isFinal = true;
            lastNode.output = NO_OUTPUT;
        }

        // push conflicting outputs forward, only as far as
        // needed
        for (int idx = 1; idx < prefixLenPlus1; idx++)
        {
            UnCompiledNode<T> node = frontier[idx];
            UnCompiledNode<T> parentNode = frontier[idx - 1];
            T lastOutput = parentNode.GetLastOutput(input.ints[input.offset + idx - 1]);
            if (Asserts.Enabled && !ValidOutput(lastOutput))
                throw new InvalidOperationException("ValidOutput(lastOutput)");
            T commonOutputPrefix;
            if (lastOutput != NO_OUTPUT)
            {
                commonOutputPrefix = fst.outputs.Common(output, lastOutput);
                if (Asserts.Enabled && !ValidOutput(commonOutputPrefix))
                    throw new InvalidOperationException("ValidOutput(commonOutputPrefix)");
                T wordSuffix = fst.outputs.Subtract(lastOutput, commonOutputPrefix);
                if (Asserts.Enabled && !ValidOutput(wordSuffix))
                    throw new InvalidOperationException("ValidOutput(wordSuffix)");
                parentNode.SetLastOutput(input.ints[input.offset + idx - 1], commonOutputPrefix);
                node.PrependOutput(wordSuffix);
            }
            else
            {
                commonOutputPrefix = NO_OUTPUT;
            }

            output = fst.outputs.Subtract(output, commonOutputPrefix);
            if (Asserts.Enabled && !ValidOutput(output))
                throw new InvalidOperationException("ValidOutput(output)");
        }

        if (lastInput.Length() == input.length && prefixLenPlus1 == 1 + input.length)
        {
            // same input more than 1 time in a row, mapping to
            // multiple outputs
            lastNode.output = fst.outputs.Merge(lastNode.output, output);
        }
        else
        {
            // this new arc is private to this new input; set its
            // arc output to the leftover output:
            frontier[prefixLenPlus1 - 1].SetLastOutput(input.ints[input.offset + prefixLenPlus1 - 1], output);
        }

        // save last input
        lastInput.CopyInts(input);
    }

    internal virtual void SetEmptyOutput(T v)
    {
        if (fst.metadata.emptyOutput != null)
        {
            fst.metadata.emptyOutput = fst.outputs.Merge(fst.metadata.emptyOutput, v);
        }
        else
        {
            fst.metadata.emptyOutput = v;
        }
    }

    internal virtual void Finish(long newStartNode)
    {
        if (Asserts.Enabled && !(newStartNode <= numBytesWritten))
            throw new InvalidOperationException("newStartNode<=numBytesWritten");
        if (fst.metadata.startNode != -1)
        {
            throw new InvalidOperationException("already finished");
        }

        if (newStartNode == FST.FINAL_END_NODE && fst.metadata.emptyOutput != null)
        {
            newStartNode = 0;
        }

        fst.metadata.startNode = newStartNode;
        fst.metadata.numBytes = numBytesWritten;
        // freeze the dataOutput if applicable
        if (dataOutput is ReadWriteDataOutput rwdo)
        {
            rwdo.Freeze();
        }
    }

    private bool ValidOutput(T output)
    {
        return output == NO_OUTPUT || !output.Equals(NO_OUTPUT);
    }

    /// <summary>
    /// <para>
    /// Returns the metadata of the final FST. NOTE: this will return null if nothing is accepted by
    /// the FST themselves.
    /// </para>
    /// <para>
    /// To create the FST, you need to:
    /// </para>
    /// <para>
    /// - If a FSTReader DataOutput was used, such as the one returned by <c>GetOnHeapReaderWriter(int)</c>
    /// </para>
    /// <code>
    ///     fstMetadata = fstCompiler.compile();
    ///     fst = FST.fromFSTReader(fstMetadata, fstCompiler.getFSTReader());
    /// </code>
    /// <para>
    /// - If a non-FSTReader DataOutput was used, such as <c>lucene.store.IndexOutput</c>, you need to first create the corresponding <c>lucene.store.DataInput</c>, such as <c>lucene.store.IndexInput</c> then
    /// pass it to the FST construct
    /// </para>
    /// <code>
    ///     fstMetadata = fstCompiler.compile();
    ///     fst = new FST&lt; &gt;(fstMetadata, dataInput, new OffHeapFSTStore());
    /// </code>
    /// </summary>
    public virtual FST.FSTMetadata<T> Compile()
    {
        UnCompiledNode<T> root = frontier[0];
        // minimize nodes in the last word's suffix
        FreezeTail(0);
        if (root.numArcs == 0)
        {
            if (fst.metadata.emptyOutput == null)
            {
                // return null for completely empty FST which accepts nothing
                return null;
            }
            else
            {
                // we haven't written the padding byte so far, but the FST is still valid
                WritePaddingByte();
            }
        }

        // if (DEBUG) System.out.println("  builder.finish root.isFinal=" + root.isFinal + "
        // root.output=" + root.output);
        Finish(CompileNode(root).node);
        return fst.metadata;
    }

    /// <summary>
    /// Expert: holds a pending (seen but not yet serialized) arc.
    /// </summary>
    internal class Arc<T>
    {
        // really an "unsigned" byte
        internal int label;
        internal INode target;
        internal bool isFinal;
        internal T output;
        internal T nextFinalOutput;
    }

    internal interface INode
    {
        bool IsCompiled();
    }

    public virtual long FstRamBytesUsed()
    {
        long ramBytesUsed = scratchBytes.RamBytesUsed();
        if (dataOutput is IAccountable accountable)
        {
            ramBytesUsed += accountable.RamBytesUsed();
        }

        if (suffixDedupCache != null)
        {
            ramBytesUsed += suffixDedupCache.RamBytesUsed();
        }

        return ramBytesUsed;
    }

    public virtual long FstSizeInBytes()
    {
        return numBytesWritten;
    }

    internal sealed class CompiledNode : INode
    {
        internal long node;
        public bool IsCompiled()
        {
            return true;
        }
    }

    /// <summary>
    /// Expert: holds a pending (seen but not yet serialized) Node.
    /// </summary>
    internal sealed class UnCompiledNode<T> : INode
        where T : class
    {
        internal readonly FSTCompiler<T> owner;
        internal int numArcs;
        internal Arc<T>[] arcs;
        // TODO: instead of recording isFinal/output on the
        // node, maybe we should use -1 arc to mean "end" (like
        // we do when reading the FST).  Would simplify much
        // code here...
        internal T output;
        internal bool isFinal;
        /// <summary>
        /// This node's depth, starting from the automaton root.
        /// </summary>
        internal readonly int depth;
        /// <summary>
        /// </summary>
        /// <param name = "depth">The node's depth starting from the automaton root. Needed for LUCENE-2934 (node
        ///     expansion based on conditions other than the fanout size).</param>
        internal UnCompiledNode(FSTCompiler<T> owner, int depth)
        {
            this.owner = owner;
            arcs = (Arc<T>[])(new Arc<T>[1]);
            arcs[0] = new Arc<T>();
            output = owner.NO_OUTPUT;
            this.depth = depth;
        }

        public bool IsCompiled()
        {
            return false;
        }

        internal void Clear()
        {
            numArcs = 0;
            isFinal = false;
            output = owner.NO_OUTPUT; // We don't clear the depth here because it never changes
                                      // for nodes on the frontier (even when reused).
        }

        internal T GetLastOutput(int labelToMatch)
        {
            if (Asserts.Enabled && !(numArcs > 0))
                throw new InvalidOperationException("numArcs>0");
            if (Asserts.Enabled && !(arcs[numArcs - 1].label == labelToMatch))
                throw new InvalidOperationException("arcs[numArcs-1].label==labelToMatch");
            return arcs[numArcs - 1].output;
        }

        internal void AddArc(int label, INode target)
        {
            if (Asserts.Enabled && !(label >= 0))
                throw new InvalidOperationException("label>=0");
            if (Asserts.Enabled && !(numArcs == 0 || label > arcs[numArcs - 1].label))
                throw new InvalidOperationException("arc[numArcs-1].label=" + arcs[numArcs - 1].label + " new label=" + label + " numArcs=" + numArcs);
            if (numArcs == arcs.Length)
            {
                Arc<T>[] newArcs = ArrayUtil.Grow(arcs);
                for (int arcIdx = numArcs; arcIdx < newArcs.Length; arcIdx++)
                {
                    newArcs[arcIdx] = new Arc<T>();
                }

                arcs = newArcs;
            }

            Arc<T> arc = arcs[numArcs++];
            arc.label = label;
            arc.target = target;
            arc.output = arc.nextFinalOutput = owner.NO_OUTPUT;
            arc.isFinal = false;
        }

        internal void ReplaceLast(int labelToMatch, INode target, T nextFinalOutput, bool isFinal)
        {
            if (Asserts.Enabled && !(numArcs > 0))
                throw new InvalidOperationException("numArcs>0");
            Arc<T> arc = arcs[numArcs - 1];
            if (Asserts.Enabled && !(arc.label == labelToMatch))
                throw new InvalidOperationException("arc.label=" + arc.label + " vs " + labelToMatch);
            arc.target = target;
            // assert target.node != -2;
            arc.nextFinalOutput = nextFinalOutput;
            arc.isFinal = isFinal;
        }

        internal void SetLastOutput(int labelToMatch, T newOutput)
        {
            if (Asserts.Enabled && !owner.ValidOutput(newOutput))
                throw new InvalidOperationException("owner.ValidOutput(newOutput)");
            if (Asserts.Enabled && !(numArcs > 0))
                throw new InvalidOperationException("numArcs>0");
            Arc<T> arc = arcs[numArcs - 1];
            if (Asserts.Enabled && !(arc.label == labelToMatch))
                throw new InvalidOperationException("arc.label==labelToMatch");
            arc.output = newOutput;
        }

        // pushes an output prefix forward onto all arcs
        internal void PrependOutput(T outputPrefix)
        {
            if (Asserts.Enabled && !owner.ValidOutput(outputPrefix))
                throw new InvalidOperationException("owner.ValidOutput(outputPrefix)");
            for (int arcIdx = 0; arcIdx < numArcs; arcIdx++)
            {
                arcs[arcIdx].output = owner.fst.outputs.Add(outputPrefix, arcs[arcIdx].output);
                if (Asserts.Enabled && !owner.ValidOutput(arcs[arcIdx].output))
                    throw new InvalidOperationException("owner.ValidOutput(arcs[arcIdx].output)");
            }

            if (isFinal)
            {
                output = owner.fst.outputs.Add(outputPrefix, output);
                if (Asserts.Enabled && !owner.ValidOutput(output))
                    throw new InvalidOperationException("owner.ValidOutput(output)");
            }
        }
    }

    /// <summary>
    /// Reusable buffer for building nodes with fixed length arcs (binary search or direct addressing).
    /// </summary>
    internal class FixedLengthArcsBuffer
    {
        // Initial capacity is the max length required for the header of a node with fixed length arcs:
        // header(byte) + numArcs(vint) + numBytes(vint)
        private byte[] bytes = new byte[11];
        private readonly ByteArrayDataOutput bado;
        public FixedLengthArcsBuffer()
        {
            bado = new ByteArrayDataOutput(bytes);
        }

        /// <summary>
        /// Ensures the capacity of the internal byte array. Enlarges it if needed.
        /// </summary>
        internal virtual FixedLengthArcsBuffer EnsureCapacity(int capacity)
        {
            if (bytes.Length < capacity)
            {
                bytes = new byte[ArrayUtil.Oversize(capacity, sizeof(byte))];
                bado.Reset(bytes);
            }

            return this;
        }

        internal virtual FixedLengthArcsBuffer ResetPosition()
        {
            bado.Reset(bytes);
            return this;
        }

        internal virtual FixedLengthArcsBuffer WriteByte(byte b)
        {
            bado.WriteByte(b);
            return this;
        }

        internal virtual FixedLengthArcsBuffer WriteVInt(int i)
        {
            try
            {
                bado.WriteVInt(i);
            }
            catch (IOException e)
            {
                // Never thrown.
                throw new Exception(nameof(IOException), e);
            }

            return this;
        }

        internal virtual int GetPosition()
        {
            return bado.GetPosition();
        }

        /// <summary>
        /// Gets the internal byte array.
        /// </summary>
        internal virtual byte[] GetBytes()
        {
            return bytes;
        }
    }
}
