using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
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
using static Lucene.Util.Fst.FST;

namespace Lucene.Util.Fst;
public sealed partial class FST<T> : FST, Accountable
    where T: class
{
    internal readonly FSTMetadata<T> metadata;
}
public partial class FST
{
    /// <summary>
    /// Specifies allowed range of each int input label for this FST.
    /// </summary>
    public enum INPUT_TYPE
    {
        BYTE1,
        BYTE2,
        BYTE4
    }
    
}
public sealed partial class FST<T> : FST, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(FST<T>));
}
public partial class FST
{
    internal const int BIT_FINAL_ARC = 1 << 0;
    internal const int BIT_LAST_ARC = 1 << 1;
    internal const int BIT_TARGET_NEXT = 1 << 2;
    // TODO: we can free up a bit if we can nuke this:
    internal const int BIT_STOP_NODE = 1 << 3;
    /// <summary>
    /// This flag is set if the arc has an output.
    /// </summary>
    public const int BIT_ARC_HAS_OUTPUT = 1 << 4;
    internal const int BIT_ARC_HAS_FINAL_OUTPUT = 1 << 5;
    /// <summary>
    /// Value of the arc flags to declare a node with fixed length (sparse) arcs designed for binary
    /// search.
    /// </summary>
     // We use this as a marker because this one flag is illegal by itself.
    public const byte ARCS_FOR_BINARY_SEARCH = BIT_ARC_HAS_FINAL_OUTPUT;
    /// <summary>
    /// Value of the arc flags to declare a node with fixed length dense arcs and bit table designed
    /// for direct addressing.
    /// </summary>
    internal const byte ARCS_FOR_DIRECT_ADDRESSING = 1 << 6;
    /// <summary>
    /// Value of the arc flags to declare a node with continuous arcs designed for pos the arc directly
    /// with labelToPos - firstLabel. like {@link #ARCS_FOR_BINARY_SEARCH} we use flag combinations
    /// that will not occur at the same time.
    /// </summary>
    internal const byte ARCS_FOR_CONTINUOUS = ARCS_FOR_DIRECT_ADDRESSING + ARCS_FOR_BINARY_SEARCH;
    // Increment version to change it
    protected const string FILE_FORMAT_NAME = "FST";
    /// <summary>
    /// First supported version, this is the version that was used when releasing Lucene 7.0.
    /// </summary>
    public const int VERSION_START = 6;
    protected const int VERSION_LITTLE_ENDIAN = 8;
    /// <summary>
    /// Version that started storing continuous arcs.
    /// </summary>
    public const int VERSION_CONTINUOUS_ARCS = 9;
    /// <summary>
    /// Current version.
    /// </summary>
    public const int VERSION_CURRENT = VERSION_CONTINUOUS_ARCS;
    /// <summary>
    /// Version that was used when releasing Lucene 9.0.
    /// </summary>
    public const int VERSION_90 = VERSION_LITTLE_ENDIAN;
    // Never serialized; just used to represent the virtual
    // final node w/ no arcs:
    internal const long FINAL_END_NODE = -1;
    // Never serialized; just used to represent the virtual
    // non-final node w/ no arcs:
    internal const long NON_FINAL_END_NODE = 0;
    /// <summary>
    /// If arc has this label then that arc is final/accepted
    /// </summary>
    public const int END_LABEL = -1;

}
public sealed partial class FST<T> : FST, Accountable
{
    /// <summary>
    /// The reader of the FST, used to read bytes from the underlying FST storage
    /// </summary>
    private readonly FSTReader fstReader;
    public readonly Outputs<T> outputs;
}
public partial class FST
{
    /// <summary>
    /// Represents a single arc.
    /// </summary>
    public sealed class Arc<T>
        where T : class
    {
        public int label;
        public T output;
        public long target;
        internal byte flags;
        public T nextFinalOutput;
        internal long nextArc;
        internal byte nodeFlags;
        internal int bytesPerArc;
        internal long posArcsStart;
        internal int arcIdx;
        internal int numArcs;
        // *** Fields for a direct addressing node. nodeFlags == ARCS_FOR_DIRECT_ADDRESSING.
        /// <summary>
        /// Start position in the {@link FST.BytesReader} of the presence bits for a direct addressing
        /// node, aka the bit-table
        /// </summary>
        internal long bitTableStart;
        /// <summary>
        /// First label of a direct addressing node.
        /// </summary>
        internal int firstLabel;
        /// <summary>
        /// Index of the current label of a direct addressing node. While {@link #arcIdx} is the current
        /// index in the label range, {@link #presenceIndex} is its corresponding index in the list of
        /// actually present labels. It is equal to the number of bits set before the bit at {@link
        /// #arcIdx} in the bit-table. This field is a cache to avoid to count bits set repeatedly when
        /// iterating the next arcs.
        /// </summary>
        internal int presenceIndex;
        /// <summary>
        /// Returns this
        /// </summary>
        public Arc<T> CopyFrom(Arc<T> other)
        {
            label = other.Label();
            target = other.Target();
            flags = other.Flags();
            output = other.Output();
            nextFinalOutput = other.NextFinalOutput();
            nextArc = other.NextArc();
            nodeFlags = other.NodeFlags();
            bytesPerArc = other.BytesPerArc();
            // Fields for arcs belonging to a node with fixed length arcs.
            // We could avoid copying them if bytesPerArc() == 0 (this was the case with previous code,
            // and the current code
            // still supports that), but it may actually help external uses of FST to have consistent arc
            // state, and debugging
            // is easier.
            posArcsStart = other.PosArcsStart();
            arcIdx = other.ArcIdx();
            numArcs = other.NumArcs();
            bitTableStart = other.bitTableStart;
            firstLabel = other.FirstLabel();
            presenceIndex = other.presenceIndex;
            return this;
        }

        internal bool Flag(int flag)
        {
            return FST<T>.Flag(flags, flag);
        }

        public bool IsLast()
        {
            return Flag(BIT_LAST_ARC);
        }

        public bool IsFinal()
        {
            return Flag(BIT_FINAL_ARC);
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append(" target=").Append(Target());
            b.Append(" label=0x").Append(Integer.ToHexString(Label()));
            if (Flag(BIT_FINAL_ARC))
            {
                b.Append(" final");
            }

            if (Flag(BIT_LAST_ARC))
            {
                b.Append(" last");
            }

            if (Flag(BIT_TARGET_NEXT))
            {
                b.Append(" targetNext");
            }

            if (Flag(BIT_STOP_NODE))
            {
                b.Append(" stop");
            }

            if (Flag(BIT_ARC_HAS_OUTPUT))
            {
                b.Append(" output=").Append(Output());
            }

            if (Flag(BIT_ARC_HAS_FINAL_OUTPUT))
            {
                b.Append(" nextFinalOutput=").Append(NextFinalOutput());
            }

            if (BytesPerArc() != 0)
            {
                b.Append(" arcArray(idx=").Append(ArcIdx()).Append(" of ").Append(NumArcs()).Append(")").Append("(").Append(NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING ? "da" : NodeFlags() == ARCS_FOR_CONTINUOUS ? "cs" : "bs").Append(")");
            }

            return b.ToString();
        }

        public int Label()
        {
            return label;
        }

        public T Output()
        {
            return output;
        }

        /// <summary>
        /// Ord/address to target node.
        /// </summary>
        public long Target()
        {
            return target;
        }

        public byte Flags()
        {
            return flags;
        }

        public T NextFinalOutput()
        {
            return nextFinalOutput;
        }

        /// <summary>
        /// Address (into the byte[]) of the next arc - only for list of variable length arc. Or
        /// ord/address to the next node if label == {@link #END_LABEL}.
        /// </summary>
        internal long NextArc()
        {
            return nextArc;
        }

        /// <summary>
        /// Where we are in the array; only valid if bytesPerArc != 0.
        /// </summary>
        public int ArcIdx()
        {
            return arcIdx;
        }

        /// <summary>
        /// Node header flags. Only meaningful to check if the value is either {@link
        /// #ARCS_FOR_BINARY_SEARCH} or {@link #ARCS_FOR_DIRECT_ADDRESSING} or {@link
        /// #ARCS_FOR_CONTINUOUS} (other value when bytesPerArc == 0).
        /// </summary>
        public byte NodeFlags()
        {
            return nodeFlags;
        }

        /// <summary>
        /// Where the first arc in the array starts; only valid if bytesPerArc != 0
        /// </summary>
        public long PosArcsStart()
        {
            return posArcsStart;
        }

        /// <summary>
        /// Non-zero if this arc is part of a node with fixed length arcs, which means all arcs for the
        /// node are encoded with a fixed number of bytes so that we binary search or direct address. We
        /// do when there are enough arcs leaving one node. It wastes some bytes but gives faster
        /// lookups.
        /// </summary>
        public int BytesPerArc()
        {
            return bytesPerArc;
        }

        /// <summary>
        /// How many arcs; only valid if bytesPerArc != 0 (fixed length arcs). For a node designed for
        /// binary search this is the array size. For a node designed for direct addressing, this is the
        /// label range.
        /// </summary>
        public int NumArcs()
        {
            return numArcs;
        }

        /// <summary>
        /// First label of a direct addressing node. Only valid if nodeFlags == {@link
        /// #ARCS_FOR_DIRECT_ADDRESSING} or {@link #ARCS_FOR_CONTINUOUS}.
        /// </summary>
        internal int FirstLabel()
        {
            return firstLabel;
        }

        /// <summary>
        /// Helper methods to read the bit-table of a direct addressing node. Only valid for {@link Arc}
        /// with {@link Arc#nodeFlags()} == {@code ARCS_FOR_DIRECT_ADDRESSING}.
        /// </summary>
        internal class BitTable
        {
            /// <summary>
            /// See {@link BitTableUtil#isBitSet(int, FST.BytesReader)}.
            /// </summary>
            internal static bool IsBitSet<T>(int bitIndex, Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                @in.SetPosition(arc.bitTableStart);
                return BitTableUtil.IsBitSet(bitIndex, @in);
            }

            /// <summary>
            /// See {@link BitTableUtil#countBits(int, FST.BytesReader)}. The count of bit set is the
            /// number of arcs of a direct addressing node.
            /// </summary>
            internal static int CountBits<T>(Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                @in.SetPosition(arc.bitTableStart);
                return BitTableUtil.CountBits(GetNumPresenceBytes(arc.NumArcs()), @in);
            }

            /// <summary>
            /// See {@link BitTableUtil#countBitsUpTo(int, FST.BytesReader)}.
            /// </summary>
            internal static int CountBitsUpTo<T>(int bitIndex, Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                @in.SetPosition(arc.bitTableStart);
                return BitTableUtil.CountBitsUpTo(bitIndex, @in);
            }

            /// <summary>
            /// See {@link BitTableUtil#nextBitSet(int, int, FST.BytesReader)}.
            /// </summary>
            internal static int NextBitSet<T>(int bitIndex, Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                @in.SetPosition(arc.bitTableStart);
                return BitTableUtil.NextBitSet(bitIndex, GetNumPresenceBytes(arc.NumArcs()), @in);
            }

            /// <summary>
            /// See {@link BitTableUtil#previousBitSet(int, FST.BytesReader)}.
            /// </summary>
            internal static int PreviousBitSet<T>(int bitIndex, Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                @in.SetPosition(arc.bitTableStart);
                return BitTableUtil.PreviousBitSet(bitIndex, @in);
            }

            /// <summary>
            /// Asserts the bit-table of the provided {@link Arc} is valid.
            /// </summary>
            internal static bool AssertIsValid<T>(Arc<T> arc, FST.BytesReader @in)
                where T : class
            {
                if (Asserts.Enabled && !(arc.BytesPerArc() > 0))
                    throw new InvalidOperationException("arc.BytesPerArc()>0");
                if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
                    throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
                // First bit must be set.
                if (Asserts.Enabled && !(IsBitSet(0, arc, @in)))
                    throw new InvalidOperationException("IsBitSet(0,arc,@in)");
                // Last bit must be set.
                if (Asserts.Enabled && !(IsBitSet(arc.NumArcs() - 1, arc, @in)))
                    throw new InvalidOperationException("IsBitSet(arc.NumArcs()-1,arc,@in)");
                // No bit set after the last arc.
                if (Asserts.Enabled && !(NextBitSet(arc.NumArcs() - 1, arc, @in) == -1))
                    throw new InvalidOperationException("NextBitSet(arc.NumArcs()-1,arc,@in)==-1");
                return true;
            }
        }
    }

    internal static bool Flag(int flags, int bit)
    {
        return (flags & bit) != 0;
    }

    internal static readonly int DEFAULT_MAX_BLOCK_BITS = Constants.JRE_IS_64BIT ? 30 : 28;
}
public sealed partial class FST<T> : FST, Accountable
    where T : class
{
    /// <summary>
    /// Load a previously saved FST with a DataInput for metadata using an {@link OnHeapFSTStore} with
    /// maxBlockBits set to {@link #DEFAULT_MAX_BLOCK_BITS}
    /// </summary>
    public FST(FSTMetadata<T> metadata, Lucene.Store.DataInput @in) : this(metadata, new OnHeapFSTStore(FST.DEFAULT_MAX_BLOCK_BITS, @in, metadata.numBytes))
    {
    }

    /// <summary>
    /// Create the FST with a metadata object and a FSTReader.
    /// </summary>
    internal FST(FSTMetadata<T> metadata, FSTReader fstReader)
    {
        if (Asserts.Enabled && !(fstReader != null))
            throw new InvalidOperationException("fstReader!=null");
        this.metadata = Objects.RequireNonNull(metadata, "FSTMetadata cannot be null");
        this.outputs = metadata.outputs;
        this.fstReader = fstReader;
    }

}
public partial class FST
{
    /// <summary>
    /// Create a FST from a {@link FSTReader}. Return null if the metadata is null.
    /// </summary>
    /// <param name = "fstMetadata">the metadata</param>
    /// <param name = "fstReader">the FSTReader</param>
    /// <returns>the FST</returns>
    public static FST<T> FromFSTReader<T>(FST.FSTMetadata<T> fstMetadata, FSTReader fstReader)
        where T : class
    {
        // FSTMetadata could be null if there is no node accepted by the FST
        if (fstMetadata == null)
        {
            return null;
        }

        return new FST<T>(fstMetadata, Objects.RequireNonNull(fstReader, "FSTReader cannot be null"));
    }

    /// <summary>
    /// Read the FST metadata from DataInput
    /// </summary>
    /// <param name = "metaIn">the DataInput of the metadata</param>
    /// <param name = "outputs">the FST outputs</param>
    /// <returns>the FST metadata</returns>
    /// <param name = "<T>">the output type</param>
    /// <exception cref = "IOException">if exception occurred during parsing</exception>
    public static FSTMetadata<T> ReadMetadata<T>(Lucene.Store.DataInput metaIn, Outputs<T> outputs)
         where T : class
    {
        // NOTE: only reads formats VERSION_START up to VERSION_CURRENT; we don't have
        // back-compat promise for FSTs (they are experimental), but we are sometimes able to offer it
        int version = CodecUtil.CheckHeader(metaIn, FILE_FORMAT_NAME, VERSION_START, VERSION_CURRENT);
        T emptyOutput;
        if (metaIn.ReadByte() == 1)
        {
            // accepts empty string
            // 1 KB blocks:
            ReadWriteDataOutput emptyBytes = (ReadWriteDataOutput)(FSTCompiler<T>.GetOnHeapReaderWriter(10));
            int intnumBytes = metaIn.ReadVInt();
            emptyBytes.CopyBytes(metaIn, intnumBytes);
            emptyBytes.Freeze();
            // De-serialize empty-string output:
            FST.BytesReader reader = emptyBytes.GetReverseBytesReader();
            // NoOutputs uses 0 bytes when writing its output,
            // so we have to check here else BytesStore gets
            // angry:
            if (intnumBytes > 0)
            {
                reader.SetPosition(intnumBytes - 1);
            }

            emptyOutput = outputs.ReadFinalOutput(reader);
        }
        else
        {
            emptyOutput = default(T);
        }

        INPUT_TYPE inputType;
        byte t = metaIn.ReadByte();
        inputType = t switch
        {
            0 => INPUT_TYPE.BYTE1,
            1 => INPUT_TYPE.BYTE2,
            2 => INPUT_TYPE.BYTE4,
            _ => throw new Lucene.Index.CorruptIndexException("invalid input type " + t, metaIn)};
        long startNode = metaIn.ReadVLong();
        long numBytes = metaIn.ReadVLong();
        return new FSTMetadata<T>(inputType, outputs, emptyOutput, startNode, version, numBytes);
    }

}
public sealed partial class FST<T> : FST, Accountable
{

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + fstReader.RamBytesUsed();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(input=" + metadata.inputType + ",output=" + outputs;
    }

    public long NumBytes()
    {
        return metadata.numBytes;
    }

    public T GetEmptyOutput()
    {
        return metadata.emptyOutput;
    }

    public FSTMetadata<T> GetMetadata()
    {
        return metadata;
    }

    /// <summary>
    /// Save the FST to DataOutput.
    /// </summary>
    /// <param name = "metaOut">the DataOutput to write the metadata to</param>
    /// <param name = "out">the DataOutput to write the FST bytes to</param>
    public void Save(Lucene.Store.DataOutput metaOut, Lucene.Store.DataOutput @out)
    {
        metadata.Save(metaOut);
        fstReader.WriteTo(@out);
    }

    /// <summary>
    /// Writes an automaton to a file.
    /// </summary>
    public void Save(System.IO.FileSystemInfo path)
    {
        using (System.IO.Stream os = new System.IO.BufferedStream(Files.NewOutputStream(path)))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(os);
            Save(@out, @out);
        }
    }

    /// <summary>
    /// Reads an automaton from a file.
    /// </summary>
    public static FST<T> Read<T>(System.IO.FileSystemInfo path, Outputs<T> outputs)
        where T : class
    {
        using (System.IO.Stream @is = Files.NewInputStream(path))
        {
            Lucene.Store.DataInput @in = new InputStreamDataInput(new System.IO.BufferedStream(@is));
            return new FST<T>(FST<T>.ReadMetadata<T>(@in, outputs), @in);
        }
    }

    /// <summary>
    /// Reads one BYTE1/2/4 label from the provided {@link DataInput}.
    /// </summary>
    public int ReadLabel(Lucene.Store.DataInput @in)
    {
        int v;
        if (metadata.inputType == INPUT_TYPE.BYTE1)
        {
            // Unsigned byte:
            v = @in.ReadByte() & 0xFF;
        }
        else if (metadata.inputType == INPUT_TYPE.BYTE2)
        {
            // Unsigned short:
            if (metadata.version < VERSION_LITTLE_ENDIAN)
            {
                v = ShortUtils.ReverseBytes(@in.ReadShort()) & 0xFFFF;
            }
            else
            {
                v = @in.ReadShort() & 0xFFFF;
            }
        }
        else
        {
            v = @in.ReadVInt();
        }

        return v;
    }

}
public partial class FST
{
    /// <summary>
    /// returns true if the node at this address has any outgoing arcs
    /// </summary>
    public static bool TargetHasArcs<T>(Arc<T> arc)
        where T : class
    {
        return arc.Target() > 0;
    }

    /// <summary>
    /// Gets the number of bytes required to flag the presence of each arc in the given label range,
    /// one bit per arc.
    /// </summary>
    internal static int GetNumPresenceBytes(int labelRange)
    {
        if (Asserts.Enabled && !(labelRange >= 0))
            throw new InvalidOperationException("labelRange>=0");
        return (labelRange + 7) >> 3;
    }

}
public sealed partial class FST<T> : FST, Accountable
{
    /// <summary>
    /// Reads the presence bits of a direct-addressing node. Actually we don't read them here, we just
    /// keep the pointer to the bit-table start and we skip them.
    /// </summary>
    private void ReadPresenceBytes(Arc<T> arc, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(arc.BytesPerArc() > 0))
            throw new InvalidOperationException("arc.BytesPerArc()>0");
        if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING))
            throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_DIRECT_ADDRESSING");
        arc.bitTableStart = @in.GetPosition();
        @in.SkipBytes(GetNumPresenceBytes(arc.NumArcs()));
    }

    /// <summary>
    /// Fills virtual 'start' arc, ie, an empty incoming arc to the FST's start node
    /// </summary>
    public Arc<T> GetFirstArc(Arc<T> arc)
    {
        T NO_OUTPUT = outputs.GetNoOutput();
        if (metadata.emptyOutput != null)
        {
            arc.flags = BIT_FINAL_ARC | BIT_LAST_ARC;
            arc.nextFinalOutput = metadata.emptyOutput;
            if (metadata.emptyOutput != NO_OUTPUT)
            {
                arc.flags = (byte)((arc.Flags() | BIT_ARC_HAS_FINAL_OUTPUT));
            }
        }
        else
        {
            arc.flags = BIT_LAST_ARC;
            arc.nextFinalOutput = NO_OUTPUT;
        }

        arc.output = NO_OUTPUT;
        // If there are no nodes, ie, the FST only accepts the
        // empty string, then startNode is 0
        arc.target = metadata.startNode;
        return arc;
    }

    /// <summary>
    /// Follows the <code>follow</code> arc and reads the last arc of its target; this changes the
    /// provided <code>arc</code> (2nd arg) in-place and returns it.
    /// </summary>
    /// <returns>Returns the second argument (<code>arc</code>).</returns>
    internal Arc<T> ReadLastTargetArc(Arc<T> follow, Arc<T> arc, FST.BytesReader @in)
    {
        // System.out.println("readLast");
        if (!TargetHasArcs(follow))
        {
            // System.out.println("  end node");
            if (Asserts.Enabled && !(follow.IsFinal()))
                throw new InvalidOperationException("follow.IsFinal()");
            arc.label = END_LABEL;
            arc.target = FINAL_END_NODE;
            arc.output = follow.NextFinalOutput();
            arc.flags = BIT_LAST_ARC;
            arc.nodeFlags = arc.flags;
        }
        else
        {
            @in.SetPosition(follow.Target());
            byte flags = arc.nodeFlags = @in.ReadByte();
            if (flags == ARCS_FOR_BINARY_SEARCH || flags == ARCS_FOR_DIRECT_ADDRESSING || flags == ARCS_FOR_CONTINUOUS)
            {
                // Special arc which is actually a node header for fixed length arcs.
                // Jump straight to end to find the last arc.
                arc.numArcs = @in.ReadVInt();
                arc.bytesPerArc = @in.ReadVInt();
                // System.out.println("  array numArcs=" + arc.numArcs + " bpa=" + arc.bytesPerArc);
                if (flags == ARCS_FOR_DIRECT_ADDRESSING)
                {
                    ReadPresenceBytes(arc, @in);
                    arc.firstLabel = ReadLabel(@in);
                    arc.posArcsStart = @in.GetPosition();
                    ReadLastArcByDirectAddressing(arc, @in);
                }
                else if (flags == ARCS_FOR_BINARY_SEARCH)
                {
                    arc.arcIdx = arc.NumArcs() - 2;
                    arc.posArcsStart = @in.GetPosition();
                    ReadNextRealArc(arc, @in);
                }
                else
                {
                    arc.firstLabel = ReadLabel(@in);
                    arc.posArcsStart = @in.GetPosition();
                    ReadLastArcByContinuous(arc, @in);
                }
            }
            else
            {
                arc.flags = flags;
                // non-array: linear scan
                arc.bytesPerArc = 0;
                // System.out.println("  scan");
                while (!arc.IsLast())
                {
                    // skip this arc:
                    ReadLabel(@in);
                    if (arc.Flag(BIT_ARC_HAS_OUTPUT))
                    {
                        outputs.SkipOutput(@in);
                    }

                    if (arc.Flag(BIT_ARC_HAS_FINAL_OUTPUT))
                    {
                        outputs.SkipFinalOutput(@in);
                    }

                    if (arc.Flag(BIT_STOP_NODE))
                    {
                    }
                    else if (arc.Flag(BIT_TARGET_NEXT))
                    {
                    }
                    else
                    {
                        ReadUnpackedNodeTarget(@in);
                    }

                    arc.flags = @in.ReadByte();
                }

                // Undo the byte flags we read:
                @in.SkipBytes(-1);
                arc.nextArc = @in.GetPosition();
                ReadNextRealArc(arc, @in);
            }

            if (Asserts.Enabled && !(arc.IsLast()))
                throw new InvalidOperationException("arc.IsLast()");
        }

        return arc;
    }

    private long ReadUnpackedNodeTarget(FST.BytesReader @in)
    {
        return @in.ReadVLong();
    }

    /// <summary>
    /// Follow the <code>follow</code> arc and read the first arc of its target; this changes the
    /// provided <code>arc</code> (2nd arg) in-place and returns it.
    /// </summary>
    /// <returns>Returns the second argument (<code>arc</code>).</returns>
    public Arc<T> ReadFirstTargetArc(Arc<T> follow, Arc<T> arc, FST.BytesReader @in)
    {
        // int pos = address;
        // System.out.println("    readFirstTarget follow.target=" + follow.target + " isFinal=" +
        // follow.isFinal());
        if (follow.IsFinal())
        {
            // Insert "fake" final first arc:
            arc.label = END_LABEL;
            arc.output = follow.NextFinalOutput();
            arc.flags = BIT_FINAL_ARC;
            if (follow.Target() <= 0)
            {
                arc.flags |= BIT_LAST_ARC;
            }
            else
            {
                // NOTE: nextArc is a node (not an address!) in this case:
                arc.nextArc = follow.Target();
            }

            arc.target = FINAL_END_NODE;
            arc.nodeFlags = arc.flags;
            // System.out.println("    insert isFinal; nextArc=" + follow.target + " isLast=" +
            // arc.isLast() + " output=" + outputs.outputToString(arc.output));
            return arc;
        }
        else
        {
            return ReadFirstRealTargetArc(follow.Target(), arc, @in);
        }
    }

    private void ReadFirstArcInfo(long nodeAddress, Arc<T> arc, FST.BytesReader @in)
    {
        @in.SetPosition(nodeAddress);
        byte flags = arc.nodeFlags = @in.ReadByte();
        if (flags == ARCS_FOR_BINARY_SEARCH || flags == ARCS_FOR_DIRECT_ADDRESSING || flags == ARCS_FOR_CONTINUOUS)
        {
            // Special arc which is actually a node header for fixed length arcs.
            arc.numArcs = @in.ReadVInt();
            arc.bytesPerArc = @in.ReadVInt();
            arc.arcIdx = -1;
            if (flags == ARCS_FOR_DIRECT_ADDRESSING)
            {
                ReadPresenceBytes(arc, @in);
                arc.firstLabel = ReadLabel(@in);
                arc.presenceIndex = -1;
            }
            else if (flags == ARCS_FOR_CONTINUOUS)
            {
                arc.firstLabel = ReadLabel(@in);
            }

            arc.posArcsStart = @in.GetPosition();
        }
        else
        {
            arc.nextArc = nodeAddress;
            arc.bytesPerArc = 0;
        }
    }

    public Arc<T> ReadFirstRealTargetArc(long nodeAddress, Arc<T> arc, FST.BytesReader @in)
    {
        ReadFirstArcInfo(nodeAddress, arc, @in);
        return ReadNextRealArc(arc, @in);
    }

    /// <summary>
    /// Returns whether <code>arc</code>'s target points to a node in expanded format (fixed length
    /// arcs).
    /// </summary>
    internal bool IsExpandedTarget(Arc<T> follow, FST.BytesReader @in)
    {
        if (!TargetHasArcs(follow))
        {
            return false;
        }
        else
        {
            @in.SetPosition(follow.Target());
            byte flags = @in.ReadByte();
            return flags == ARCS_FOR_BINARY_SEARCH || flags == ARCS_FOR_DIRECT_ADDRESSING || flags == ARCS_FOR_CONTINUOUS;
        }
    }

    /// <summary>
    /// In-place read; returns the arc.
    /// </summary>
    public Arc<T> ReadNextArc(Arc<T> arc, FST.BytesReader @in)
    {
        if (arc.Label() == END_LABEL)
        {
            // This was a fake inserted "final" arc
            if (arc.NextArc() <= 0)
            {
                throw new ArgumentException("cannot readNextArc when arc.isLast()=true");
            }

            return ReadFirstRealTargetArc(arc.NextArc(), arc, @in);
        }
        else
        {
            return ReadNextRealArc(arc, @in);
        }
    }

    /// <summary>
    /// Peeks at next arc's label; does not alter arc. Do not call this if arc.isLast()!
    /// </summary>
    internal int ReadNextArcLabel(Arc<T> arc, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(!arc.IsLast()))
            throw new InvalidOperationException("!arc.IsLast()");
        if (arc.Label() == END_LABEL)
        {
            @in.SetPosition(arc.NextArc());
            byte flags = @in.ReadByte();
            if (flags == ARCS_FOR_BINARY_SEARCH || flags == ARCS_FOR_DIRECT_ADDRESSING || flags == ARCS_FOR_CONTINUOUS)
            {
                // System.out.println("    nextArc fixed length arc");
                // Special arc which is actually a node header for fixed length arcs.
                int numArcs = @in.ReadVInt();
                // Skip bytesPerArc.
                @in.ReadVInt();
                if (flags == ARCS_FOR_BINARY_SEARCH)
                {
                    // Skip arc flags.
                    @in.ReadByte();
                }
                else if (flags == ARCS_FOR_DIRECT_ADDRESSING)
                {
                    @in.SkipBytes(GetNumPresenceBytes(numArcs));
                } // Nothing to do for ARCS_FOR_CONTINUOUS
            }
        }
        else
        {
            switch (arc.NodeFlags())
            {
                case ARCS_FOR_BINARY_SEARCH:
                    // Point to next arc, -1 to skip arc flags.
                    @in.SetPosition(arc.PosArcsStart() - (1 + arc.ArcIdx()) * (long)(arc.BytesPerArc()) - 1);
                    break;
                case ARCS_FOR_DIRECT_ADDRESSING:
                    // Direct addressing node. The label is not stored but rather inferred
                    // based on first label and arc index in the range.
                    if (Asserts.Enabled && !(Arc<T>.BitTable.AssertIsValid(arc, @in)))
                        throw new InvalidOperationException("BitTable.AssertIsValid(arc,@in)");
                    if (Asserts.Enabled && !(Arc<T>.BitTable.IsBitSet(arc.ArcIdx(), arc, @in)))
                        throw new InvalidOperationException("BitTable.IsBitSet(arc.ArcIdx(),arc,@in)");
                    int nextIndex = Arc<T>.BitTable.NextBitSet(arc.ArcIdx(), arc, @in);
                    if (Asserts.Enabled && !(nextIndex != -1))
                        throw new InvalidOperationException("nextIndex!=-1");
                    return arc.FirstLabel() + nextIndex;
                case ARCS_FOR_CONTINUOUS:
                    return arc.FirstLabel() + arc.ArcIdx() + 1;
                default:
                    // Variable length arcs - linear search.
                    if (Asserts.Enabled && !(arc.BytesPerArc() == 0))
                        throw new InvalidOperationException("arc.BytesPerArc()==0");
                    // Arcs have variable length.
                    // System.out.println("    nextArc real list");
                    // Position to next arc, -1 to skip flags.
                    @in.SetPosition(arc.NextArc() - 1);
                    break;
            }
        }

        return ReadLabel(@in);
    }

    public Arc<T> ReadArcByIndex(Arc<T> arc, FST.BytesReader @in, int idx)
    {
        if (Asserts.Enabled && !(arc.BytesPerArc() > 0))
            throw new InvalidOperationException("arc.BytesPerArc()>0");
        if (Asserts.Enabled && !(arc.NodeFlags() == ARCS_FOR_BINARY_SEARCH))
            throw new InvalidOperationException("arc.NodeFlags()==ARCS_FOR_BINARY_SEARCH");
        if (Asserts.Enabled && !(idx >= 0 && idx < arc.NumArcs()))
            throw new InvalidOperationException("idx>=0&&idx<arc.NumArcs()");
        @in.SetPosition(arc.PosArcsStart() - idx * (long)(arc.BytesPerArc()));
        arc.arcIdx = idx;
        arc.flags = @in.ReadByte();
        return ReadArc(arc, @in);
    }

    /// <summary>
    /// Reads a Continuous node arc, with the provided index in the label range.
    /// </summary>
    /// <param name = "rangeIndex">The index of the arc in the label range. It must be within the label range.</param>
    public Arc<T> ReadArcByContinuous(Arc<T> arc, FST.BytesReader @in, int rangeIndex)
    {
        if (Asserts.Enabled && !(rangeIndex >= 0 && rangeIndex < arc.NumArcs()))
            throw new InvalidOperationException("rangeIndex>=0&&rangeIndex<arc.NumArcs()");
        @in.SetPosition(arc.PosArcsStart() - rangeIndex * (long)(arc.BytesPerArc()));
        arc.arcIdx = rangeIndex;
        arc.flags = @in.ReadByte();
        return ReadArc(arc, @in);
    }

    /// <summary>
    /// Reads a present direct addressing node arc, with the provided index in the label range.
    /// </summary>
    /// <param name = "rangeIndex">The index of the arc in the label range. It must be present. The real arc
    ///     offset is computed based on the presence bits of the direct addressing node.</param>
    public Arc<T> ReadArcByDirectAddressing(Arc<T> arc, FST.BytesReader @in, int rangeIndex)
    {
        if (Asserts.Enabled && !(Arc<T>.BitTable.AssertIsValid(arc, @in)))
            throw new InvalidOperationException("BitTable.AssertIsValid(arc,@in)");
        if (Asserts.Enabled && !(rangeIndex >= 0 && rangeIndex < arc.NumArcs()))
            throw new InvalidOperationException("rangeIndex>=0&&rangeIndex<arc.NumArcs()");
        if (Asserts.Enabled && !(Arc<T>.BitTable.IsBitSet(rangeIndex, arc, @in)))
            throw new InvalidOperationException("BitTable.IsBitSet(rangeIndex,arc,@in)");
        int presenceIndex = Arc<T>.BitTable.CountBitsUpTo(rangeIndex, arc, @in);
        return ReadArcByDirectAddressing(arc, @in, rangeIndex, presenceIndex);
    }

    /// <summary>
    /// Reads a present direct addressing node arc, with the provided index in the label range and its
    /// corresponding presence index (which is the count of presence bits before it).
    /// </summary>
    private Arc<T> ReadArcByDirectAddressing(Arc<T> arc, FST.BytesReader @in, int rangeIndex, int presenceIndex)
    {
        @in.SetPosition(arc.PosArcsStart() - presenceIndex * (long)(arc.BytesPerArc()));
        arc.arcIdx = rangeIndex;
        arc.presenceIndex = presenceIndex;
        arc.flags = @in.ReadByte();
        return ReadArc(arc, @in);
    }

    /// <summary>
    /// Reads the last arc of a direct addressing node. This method is equivalent to call {@link
    /// #readArcByDirectAddressing(Arc, BytesReader, int)} with {@code rangeIndex} equal to {@code
    /// arc.numArcs() - 1}, but it is faster.
    /// </summary>
    public Arc<T> ReadLastArcByDirectAddressing(Arc<T> arc, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(Arc<T>.BitTable.AssertIsValid(arc, @in)))
            throw new InvalidOperationException("BitTable.AssertIsValid(arc,@in)");
        int presenceIndex = Arc<T>.BitTable.CountBits(arc, @in) - 1;
        return ReadArcByDirectAddressing(arc, @in, arc.NumArcs() - 1, presenceIndex);
    }

    /// <summary>
    /// Reads the last arc of a continuous node.
    /// </summary>
    public Arc<T> ReadLastArcByContinuous(Arc<T> arc, FST.BytesReader @in)
    {
        return ReadArcByContinuous(arc, @in, arc.NumArcs() - 1);
    }

    /// <summary>
    /// Never returns null, but you should never call this if arc.isLast() is true.
    /// </summary>
    public Arc<T> ReadNextRealArc(Arc<T> arc, FST.BytesReader @in)
    {
        switch (arc.NodeFlags())
        {
            case ARCS_FOR_BINARY_SEARCH:
            case ARCS_FOR_CONTINUOUS:
                if (Asserts.Enabled && !(arc.BytesPerArc() > 0))
                    throw new InvalidOperationException("arc.BytesPerArc()>0");
                arc.arcIdx++;
                if (Asserts.Enabled && !(arc.ArcIdx() >= 0 && arc.ArcIdx() < arc.NumArcs()))
                    throw new InvalidOperationException("arc.ArcIdx()>=0&&arc.ArcIdx()<arc.NumArcs()");
                @in.SetPosition(arc.PosArcsStart() - arc.ArcIdx() * (long)(arc.BytesPerArc()));
                arc.flags = @in.ReadByte();
                break;
            case ARCS_FOR_DIRECT_ADDRESSING:
                if (Asserts.Enabled && !(Arc<T>.BitTable.AssertIsValid(arc, @in)))
                    throw new InvalidOperationException("BitTable.AssertIsValid(arc,@in)");
                if (Asserts.Enabled && !(arc.ArcIdx() == -1 || Arc<T>.BitTable.IsBitSet(arc.ArcIdx(), arc, @in)))
                    throw new InvalidOperationException("arc.ArcIdx()==-1||BitTable.IsBitSet(arc.ArcIdx(),arc,@in)");
                int nextIndex = Arc<T>.BitTable.NextBitSet(arc.ArcIdx(), arc, @in);
                return ReadArcByDirectAddressing(arc, @in, nextIndex, arc.presenceIndex + 1);
            default:
                // Variable length arcs - linear search.
                if (Asserts.Enabled && !(arc.BytesPerArc() == 0))
                    throw new InvalidOperationException("arc.BytesPerArc()==0");
                @in.SetPosition(arc.NextArc());
                arc.flags = @in.ReadByte();
                break;
        }

        return ReadArc(arc, @in);
    }

    /// <summary>
    /// Reads an arc. <br>
    /// Precondition: The arc flags byte has already been read and set; the given BytesReader is
    /// positioned just after the arc flags byte.
    /// </summary>
    private Arc<T> ReadArc(Arc<T> arc, FST.BytesReader @in)
    {
        if (arc.NodeFlags() == ARCS_FOR_DIRECT_ADDRESSING || arc.NodeFlags() == ARCS_FOR_CONTINUOUS)
        {
            arc.label = arc.FirstLabel() + arc.ArcIdx();
        }
        else
        {
            arc.label = ReadLabel(@in);
        }

        if (arc.Flag(BIT_ARC_HAS_OUTPUT))
        {
            arc.output = outputs.Read(@in);
        }
        else
        {
            arc.output = outputs.GetNoOutput();
        }

        if (arc.Flag(BIT_ARC_HAS_FINAL_OUTPUT))
        {
            arc.nextFinalOutput = outputs.ReadFinalOutput(@in);
        }
        else
        {
            arc.nextFinalOutput = outputs.GetNoOutput();
        }

        if (arc.Flag(BIT_STOP_NODE))
        {
            if (arc.Flag(BIT_FINAL_ARC))
            {
                arc.target = FINAL_END_NODE;
            }
            else
            {
                arc.target = NON_FINAL_END_NODE;
            }

            // Only useful for list.
            arc.nextArc = @in.GetPosition();
        }
        else if (arc.Flag(BIT_TARGET_NEXT))
        {
            // Only useful for list.
            arc.nextArc = @in.GetPosition();
            // TODO: would be nice to make this lazy -- maybe
            // caller doesn't need the target and is scanning arcs...
            if (!arc.Flag(BIT_LAST_ARC))
            {
                if (arc.BytesPerArc() == 0)
                {
                    // must scan
                    SeekToNextNode(@in);
                }
                else
                {
                    int numArcs = arc.nodeFlags == ARCS_FOR_DIRECT_ADDRESSING ? Arc<T>.BitTable.CountBits(arc, @in) : arc.NumArcs();
                    @in.SetPosition(arc.PosArcsStart() - arc.BytesPerArc() * (long)(numArcs));
                }
            }

            arc.target = @in.GetPosition();
        }
        else
        {
            arc.target = ReadUnpackedNodeTarget(@in);
            // Only useful for list.
            arc.nextArc = @in.GetPosition();
        }

        return arc;
    }

    internal static Arc<T> ReadEndArc<T>(Arc<T> follow, Arc<T> arc)
        where T : class
    {
        if (follow.IsFinal())
        {
            if (follow.Target() <= 0)
            {
                arc.flags = FST.BIT_LAST_ARC;
            }
            else
            {
                arc.flags = 0;
                // NOTE: nextArc is a node (not an address!) in this case:
                arc.nextArc = follow.Target();
            }

            arc.output = follow.NextFinalOutput();
            arc.label = FST.END_LABEL;
            return arc;
        }
        else
        {
            return null;
        }
    }

    // TODO: could we somehow [partially] tableize arc lookups
    // like automaton?
    /// <summary>
    /// Finds an arc leaving the incoming arc, replacing the arc in place. This returns null if the arc
    /// was not found, else the incoming arc.
    /// </summary>
    public Arc<T> FindTargetArc(int labelToMatch, Arc<T> follow, Arc<T> arc, FST.BytesReader @in)
    {
        if (labelToMatch == END_LABEL)
        {
            if (follow.IsFinal())
            {
                if (follow.Target() <= 0)
                {
                    arc.flags = BIT_LAST_ARC;
                }
                else
                {
                    arc.flags = 0;
                    // NOTE: nextArc is a node (not an address!) in this case:
                    arc.nextArc = follow.Target();
                }

                arc.output = follow.NextFinalOutput();
                arc.label = END_LABEL;
                arc.nodeFlags = arc.flags;
                return arc;
            }
            else
            {
                return null;
            }
        }

        if (!TargetHasArcs(follow))
        {
            return null;
        }

        @in.SetPosition(follow.Target());
        byte flags = arc.nodeFlags = @in.ReadByte();
        if (flags == ARCS_FOR_DIRECT_ADDRESSING)
        {
            // This is in fact the label range.
            arc.numArcs = @in.ReadVInt();
            arc.bytesPerArc = @in.ReadVInt();
            ReadPresenceBytes(arc, @in);
            arc.firstLabel = ReadLabel(@in);
            arc.posArcsStart = @in.GetPosition();
            int arcIndex = labelToMatch - arc.FirstLabel();
            if (arcIndex < 0 || arcIndex >= arc.NumArcs())
            {
                // Before or after label range.
                return null;
            }
            else if (!Arc<T>.BitTable.IsBitSet(arcIndex, arc, @in))
            {
                // Arc missing in the range.
                return null;
            }

            return ReadArcByDirectAddressing(arc, @in, arcIndex);
        }
        else if (flags == ARCS_FOR_BINARY_SEARCH)
        {
            arc.numArcs = @in.ReadVInt();
            arc.bytesPerArc = @in.ReadVInt();
            arc.posArcsStart = @in.GetPosition();
            // Array is sparse; do binary search:
            int low = 0;
            int high = arc.NumArcs() - 1;
            while (low <= high)
            {
                // System.out.println("    cycle");
                int mid = (low + high) >>> 1;
                // +1 to skip over flags
                @in.SetPosition(arc.PosArcsStart() - (arc.BytesPerArc() * mid + 1));
                int midLabel = ReadLabel(@in);
                int cmp = midLabel - labelToMatch;
                if (cmp < 0)
                {
                    low = mid + 1;
                }
                else if (cmp > 0)
                {
                    high = mid - 1;
                }
                else
                {
                    arc.arcIdx = mid - 1;
                    // System.out.println("    found!");
                    return ReadNextRealArc(arc, @in);
                }
            }

            return null;
        }
        else if (flags == ARCS_FOR_CONTINUOUS)
        {
            arc.numArcs = @in.ReadVInt();
            arc.bytesPerArc = @in.ReadVInt();
            arc.firstLabel = ReadLabel(@in);
            arc.posArcsStart = @in.GetPosition();
            int arcIndex = labelToMatch - arc.FirstLabel();
            if (arcIndex < 0 || arcIndex >= arc.NumArcs())
            {
                // Before or after label range.
                return null;
            }

            arc.arcIdx = arcIndex - 1;
            return ReadNextRealArc(arc, @in);
        }

        // Linear scan
        ReadFirstArcInfo(follow.Target(), arc, @in);
        @in.SetPosition(arc.NextArc());
        while (true)
        {
            if (Asserts.Enabled && !(arc.BytesPerArc() == 0))
                throw new InvalidOperationException("arc.BytesPerArc()==0");
            flags = arc.flags = @in.ReadByte();
            long pos = @in.GetPosition();
            int label = ReadLabel(@in);
            if (label == labelToMatch)
            {
                @in.SetPosition(pos);
                return ReadArc(arc, @in);
            }
            else if (label > labelToMatch)
            {
                return null;
            }
            else if (arc.IsLast())
            {
                return null;
            }
            else
            {
                if (Flag(flags, BIT_ARC_HAS_OUTPUT))
                {
                    outputs.SkipOutput(@in);
                }

                if (Flag(flags, BIT_ARC_HAS_FINAL_OUTPUT))
                {
                    outputs.SkipFinalOutput(@in);
                }

                if (Flag(flags, BIT_STOP_NODE) == false && Flag(flags, BIT_TARGET_NEXT) == false)
                {
                    ReadUnpackedNodeTarget(@in);
                }
            }
        }
    }

    private void SeekToNextNode(FST.BytesReader @in)
    {
        while (true)
        {
            int flags = @in.ReadByte();
            ReadLabel(@in);
            if (Flag(flags, BIT_ARC_HAS_OUTPUT))
            {
                outputs.SkipOutput(@in);
            }

            if (Flag(flags, BIT_ARC_HAS_FINAL_OUTPUT))
            {
                outputs.SkipFinalOutput(@in);
            }

            if (Flag(flags, BIT_STOP_NODE) == false && Flag(flags, BIT_TARGET_NEXT) == false)
            {
                ReadUnpackedNodeTarget(@in);
            }

            if (Flag(flags, BIT_LAST_ARC))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Returns a {@link BytesReader} for this FST, positioned at position 0.
    /// </summary>
    public FST.BytesReader GetBytesReader()
    {
        return fstReader.GetReverseBytesReader();
    }

}
public partial class FST
{
    /// <summary>
    /// Reads bytes stored in an FST.
    /// </summary>
    public abstract class BytesReader : Lucene.Store.DataInput
    {
        /// <summary>
        /// Get current read position.
        /// </summary>
        public abstract long GetPosition();
        /// <summary>
        /// Set current read position.
        /// </summary>
        public abstract void SetPosition(long pos);
    }

    /// <summary>
    /// Represents the FST metadata.
    /// </summary>
    /// <param name = "<T>">the FST output type</param>
    public sealed class FSTMetadata<T>
    {
        internal readonly INPUT_TYPE inputType;
        internal readonly Outputs<T> outputs;
        internal readonly int version;
        // if non-null, this FST accepts the empty string and
        // produces this output
        internal T? emptyOutput;
        internal long startNode;
        internal long numBytes;
        public FSTMetadata(INPUT_TYPE inputType, Outputs<T> outputs, T emptyOutput, long startNode, int version, long numBytes)
        {
            this.inputType = inputType;
            this.outputs = outputs;
            this.emptyOutput = emptyOutput;
            this.startNode = startNode;
            this.version = version;
            this.numBytes = numBytes;
        }

        /// <summary>
        /// Returns the version constant of the binary format this FST was written in. See the {@code
        /// static final int VERSION} constants in FST's javadoc, e.g. {@link
        /// FST#VERSION_CONTINUOUS_ARCS}.
        /// </summary>
        public int GetVersion()
        {
            return version;
        }

        public T GetEmptyOutput()
        {
            return emptyOutput;
        }

        public long GetNumBytes()
        {
            return numBytes;
        }

        /// <summary>
        /// Save the metadata to a DataOutput
        /// </summary>
        /// <param name = "metaOut">the DataOutput to write the metadata to</param>
        public void Save(Lucene.Store.DataOutput metaOut)
        {
            CodecUtil.WriteHeader(metaOut, FILE_FORMAT_NAME, VERSION_CURRENT);
            // TODO: really we should encode this as an arc, arriving
            // to the root node, instead of special casing here:
            if (emptyOutput != null)
            {
                // Accepts empty string
                metaOut.WriteByte((byte)(1));
                // Serialize empty-string output:
                ByteBuffersDataOutput ros = new ByteBuffersDataOutput();
                outputs.WriteFinalOutput(emptyOutput, ros);
                byte[] emptyOutputBytes = ros.ToArrayCopy();
                int emptyLen = emptyOutputBytes.Length;
                // reverse
                int stopAt = emptyLen / 2;
                int upto = 0;
                while (upto < stopAt)
                {
                    byte b = emptyOutputBytes[upto];
                    emptyOutputBytes[upto] = emptyOutputBytes[emptyLen - upto - 1];
                    emptyOutputBytes[emptyLen - upto - 1] = b;
                    upto++;
                }

                metaOut.WriteVInt(emptyLen);
                metaOut.WriteBytes(emptyOutputBytes, 0, emptyLen);
            }
            else
            {
                metaOut.WriteByte((byte)(0));
            }

            byte t;
            if (inputType == INPUT_TYPE.BYTE1)
            {
                t = 0;
            }
            else if (inputType == INPUT_TYPE.BYTE2)
            {
                t = 1;
            }
            else
            {
                t = 2;
            }

            metaOut.WriteByte(t);
            metaOut.WriteVLong(startNode);
            metaOut.WriteVLong(numBytes);
        }
    }
}
