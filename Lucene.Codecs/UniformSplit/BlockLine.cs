using Lucene.Store;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// One term block line.
/// </para>
/// <para>
/// Contains a term and its details as a <see cref="Lucene.Codecs.BlockTermState"/>.
/// </para>
/// <para>
/// The line is written to the <see cref="UniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see> in two parts. The first part is the term followed by an offset to the details region. The
/// second part is the term <see cref="Lucene.Codecs.BlockTermState"/>, written in the details region, after all the
/// terms of the block.
/// </para>
/// <para>
/// The separate details region allows fast scan of the terms without having to decode the details
/// for each term. At read time, the <see cref="Lucene.Codecs.UniformSplit.BlockLine.Serializer.ReadLine"/> only reads the term and
/// its offset to the details. The corresponding <see cref="Lucene.Codecs.BlockTermState"/> is decoded on demand in the
/// <see cref="BlockReader"/> (see <see cref="BlockReader.ReadTermStateIfNotRead"/>).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockLine : IAccountable
{
    private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(BlockLine));
    protected TermBytes termBytes;
    protected int termStateRelativeOffset;
    /// <summary>
    /// Only used for writing.
    /// </summary>
    protected readonly BlockTermState termState;
    /// <summary>
    /// Constructor used for writing a <see cref="Lucene.Codecs.UniformSplit.BlockLine"/>.
    /// </summary>
    protected internal BlockLine(TermBytes termBytes, BlockTermState termState) : this(termBytes, -1, termState)
    {
    }

    /// <summary>
    /// Constructor used for reading a <see cref="Lucene.Codecs.UniformSplit.BlockLine"/>.
    /// </summary>
    protected internal BlockLine(TermBytes termBytes, int termStateRelativeOffset) : this(termBytes, termStateRelativeOffset, null)
    {
    }

    private BlockLine(TermBytes termBytes, int termStateRelativeOffset, BlockTermState termState)
    {
        Reset(termBytes, termStateRelativeOffset);
        this.termState = termState;
    }

    /// <summary>
    /// Resets this <see cref="Lucene.Codecs.UniformSplit.BlockLine"/> to reuse it when reading.
    /// </summary>
    protected virtual BlockLine Reset(TermBytes termBytes, int termStateRelativeOffset)
    {
        if (Asserts.Enabled && !(termState == null))
            throw new InvalidOperationException("termState==null");
        this.termBytes = termBytes;
        this.termStateRelativeOffset = termStateRelativeOffset;
        return this;
    }

    public virtual TermBytes GetTermBytes()
    {
        return termBytes;
    }

    /// <returns>The offset of the <c>lucene.index.TermState</c> bytes in the block,
    ///     relatively to the term states base offset.</returns>
    public virtual int GetTermStateRelativeOffset()
    {
        return termStateRelativeOffset;
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_USAGE + termBytes.RamBytesUsed() + RamUsageUtil.RamBytesUsed(termState);
    }

    /// <summary>
    /// Reads/writes block lines with terms encoded incrementally inside a block. This class keeps a
    /// state of the previous term read to decode the next term.
    /// </summary>
    public class Serializer : IAccountable
    {
        private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Serializer));
        protected readonly BytesRef currentTerm;
        public Serializer()
        {
            currentTerm = new BytesRef(64);
        }

        /// <summary>
        /// Reads the current line.
        /// </summary>
        /// <param name="isIncrementalEncodingSeed">Whether the term is a seed of the incremental encoding.
        ///     <c>true</c> for the first and middle term, <c>false</c> for other terms.</param>
        /// <param name="reuse">A <see cref="BlockLine"/> instance to reuse; or null if none.</param>
        public virtual BlockLine ReadLine(DataInput blockInput, bool isIncrementalEncodingSeed, BlockLine reuse)
        {
            int termStateRelativeOffset = blockInput.ReadVInt();
            if (termStateRelativeOffset < 0)
            {
                throw new CorruptIndexException("Illegal termStateRelativeOffset= " + termStateRelativeOffset, blockInput);
            }

            return reuse == null ? new BlockLine(ReadIncrementallyEncodedTerm(blockInput, isIncrementalEncodingSeed, null), termStateRelativeOffset) : reuse.Reset(ReadIncrementallyEncodedTerm(blockInput, isIncrementalEncodingSeed, reuse.termBytes), termStateRelativeOffset);
        }

        /// <summary>
        /// Writes a line and its offset to the corresponding term state details in the details region.
        /// </summary>
        /// <param name="blockOutput">The output pointing to the block terms region.</param>
        /// <param name="termStateRelativeOffset">The offset to the corresponding term state details in the
        ///     details region.</param>
        /// <param name="isIncrementalEncodingSeed">Whether the term is a seed of the incremental encoding.
        ///     <c>true</c> for the first and middle term, <c>false</c> for other terms.</param>
        public virtual void WriteLine(DataOutput blockOutput, BlockLine line, BlockLine previousLine, int termStateRelativeOffset, bool isIncrementalEncodingSeed)
        {
            blockOutput.WriteVInt(termStateRelativeOffset);
            WriteIncrementallyEncodedTerm(line.GetTermBytes(), previousLine == null ? null : previousLine.GetTermBytes(), isIncrementalEncodingSeed, blockOutput);
        }

        /// <summary>
        /// Writes the term state details of a line in the details region.
        /// </summary>
        /// <param name = "termStatesOutput">The output pointing to the details region.</param>
        protected internal virtual void WriteLineTermState(DataOutput termStatesOutput, BlockLine line, FieldInfo fieldInfo, DeltaBaseTermStateSerializer encoder)
        {
            if (Asserts.Enabled && !(line.termState != null))
                throw new InvalidOperationException("line.termState!=null");
            encoder.WriteTermState(termStatesOutput, fieldInfo, line.termState);
        }

        protected virtual void WriteIncrementallyEncodedTerm(TermBytes termBytes, TermBytes previousTermBytes, bool isIncrementalEncodingSeed, DataOutput blockOutput)
        {
            BytesRef term = termBytes.GetTerm();
            if (Asserts.Enabled && !(term.offset == 0))
                throw new InvalidOperationException("term.offset==0");
            if (isIncrementalEncodingSeed)
            {
                // Mdp length is always 1 for an incremental encoding seed.
                blockOutput.WriteVLong(term.length);
                blockOutput.WriteBytes(term.bytes, 0, term.length);
                return;
            }

            if (term.length == 0)
            {
                // Empty term.
                blockOutput.WriteVLong(0);
                return;
            }

            if (Asserts.Enabled && !(previousTermBytes != null))
                throw new InvalidOperationException("previousTermBytes!=null");
            if (Asserts.Enabled && !(termBytes.GetMdpLength() >= 1))
                throw new InvalidOperationException("termBytes.GetMdpLength()>=1");
            int numMdpBits = NumBitsToEncode(previousTermBytes.GetTerm().length);
            if (Asserts.Enabled && !(NumBitsToEncode(termBytes.GetMdpLength() - 1) <= numMdpBits))
                throw new InvalidOperationException("NumBitsToEncode(termBytes.GetMdpLength()-1)<=numMdpBits");
            long mdpAndSuffixLengths = (((long)termBytes.GetSuffixLength()) << numMdpBits) | (termBytes.GetMdpLength() - 1L);
            if (Asserts.Enabled && !(mdpAndSuffixLengths != 0))
                throw new InvalidOperationException("mdpAndSuffixLengths!=0");
            blockOutput.WriteVLong(mdpAndSuffixLengths);
            blockOutput.WriteBytes(term.bytes, termBytes.GetSuffixOffset(), termBytes.GetSuffixLength());
        }

        protected virtual TermBytes ReadIncrementallyEncodedTerm(DataInput blockInput, bool isIncrementalEncodingSeed, TermBytes reuse)
        {
            if (Asserts.Enabled && !(currentTerm.offset == 0))
                throw new InvalidOperationException("currentTerm.offset==0");
            int mdpLength;
            if (isIncrementalEncodingSeed)
            {
                int length = (int)blockInput.ReadVLong();
                mdpLength = length == 0 ? 0 : 1;
                ReadBytes(blockInput, currentTerm, 0, length);
            }
            else
            {
                long mdpAndSuffixLengths = blockInput.ReadVLong();
                if (mdpAndSuffixLengths == 0)
                {
                    // Empty term.
                    mdpLength = 0;
                    currentTerm.length = 0;
                }
                else
                {
                    int numMdpBits = NumBitsToEncode(currentTerm.length);
                    mdpLength = (int)(mdpAndSuffixLengths & ((1 << numMdpBits) - 1)) + 1; // Get rightmost numMdpBits.
                    // Get remaining left bits.
                    int suffixLength = (int)(mdpAndSuffixLengths >>> numMdpBits);
                    if (Asserts.Enabled && !(mdpLength >= 1))
                        throw new InvalidOperationException("mdpLength>=1");
                    if (Asserts.Enabled && !(suffixLength >= 1))
                        throw new InvalidOperationException("suffixLength>=1");
                    ReadBytes(blockInput, currentTerm, mdpLength - 1, suffixLength);
                }
            }

            return reuse == null ? new TermBytes(mdpLength, currentTerm) : reuse.Reset(mdpLength, currentTerm);
        }

        /// <summary>
        /// Reads <c>length</c> bytes from the given <see cref="DataInput"/> and stores them at <c>offset</c>
        /// in <c>bytes.bytes</c>.
        /// </summary>
        protected virtual void ReadBytes(DataInput input, BytesRef bytes, int offset, int length)
        {
            if (Asserts.Enabled && !(bytes.offset == 0))
                throw new InvalidOperationException("bytes.offset==0");
            bytes.length = offset + length;
            bytes.bytes = ArrayUtil.Grow(bytes.bytes, bytes.length);
            input.ReadBytes(bytes.bytes, offset, length);
        }

        public virtual long RamBytesUsed()
        {
            return BASE_RAM_USAGE + RamUsageUtil.RamBytesUsed(currentTerm);
        }

        /// <summary>
        /// Gets the number of bits required to encode the value of the provided int. Returns 0 for int
        /// value 0. Equivalent to (log2(i) + 1).
        /// </summary>
        protected static int NumBitsToEncode(int i)
        {
            return 32 - Integer.NumberOfLeadingZeros(i);
        }
    }
}
