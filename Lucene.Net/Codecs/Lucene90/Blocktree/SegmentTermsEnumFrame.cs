using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Fst;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
internal sealed class SegmentTermsEnumFrame
{
    // Our index in stack[]:
    internal readonly int ord;
    internal bool hasTerms;
    internal bool hasTermsOrig;
    internal bool isFloor;
    internal FST.Arc<BytesRef> arc;
    // File pointer where this block was loaded from
    internal long fp;
    internal long fpOrig;
    internal long fpEnd;
    // for stats
    internal long totalSuffixBytes;
    internal byte[] suffixBytes = new byte[128];
    internal readonly ByteArrayDataInput suffixesReader = new ByteArrayDataInput();
    internal byte[] suffixLengthBytes;
    internal readonly ByteArrayDataInput suffixLengthsReader;
    internal byte[] statBytes = new byte[64];
    internal int statsSingletonRunLength = 0;
    internal readonly ByteArrayDataInput statsReader = new ByteArrayDataInput();
    internal int rewindPos;
    internal readonly ByteArrayDataInput floorDataReader = new ByteArrayDataInput();
    // Length of prefix shared by all terms in this block
    internal int prefixLength;
    // Number of entries (term or sub-block) in this block
    internal int entCount;
    // isn't loaded yet
    internal int nextEnt;
    // or, it's the last sub-block of a floor block
    internal bool isLastInFloor;
    // True if all entries are terms
    internal bool isLeafBlock;
    // True if all entries have the same length.
    internal bool allEqual;
    internal long lastSubFP;
    internal int nextFloorLabel;
    internal int numFollowFloorBlocks;
    // metaData
    internal int metaDataUpto;
    internal readonly BlockTermState state;
    // metadata buffer
    internal byte[] bytes = new byte[32];
    internal readonly ByteArrayDataInput bytesReader = new ByteArrayDataInput();
    private readonly SegmentTermsEnum ste;
    public SegmentTermsEnumFrame(SegmentTermsEnum ste, int ord)
    {
        this.ste = ste;
        this.ord = ord;
        this.state = ste.fr.parent.postingsReader.NewTermState();
        this.state.totalTermFreq = -1;
        suffixLengthBytes = new byte[32];
        suffixLengthsReader = new ByteArrayDataInput();
    }

    public void SetFloorData(SegmentTermsEnum.OutputAccumulator outputAccumulator)
    {
        outputAccumulator.SetFloorData(floorDataReader);
        rewindPos = floorDataReader.GetPosition();
        numFollowFloorBlocks = floorDataReader.ReadVInt();
        nextFloorLabel = floorDataReader.ReadByte() & 0xff;
    }

    public int GetTermBlockOrd()
    {
        return isLeafBlock ? nextEnt : state.termBlockOrd;
    }

    internal void LoadNextFloorBlock()
    {
        // }
        if (!(arc == null || isFloor))
            throw new InvalidOperationException("arc=" + arc + " isFloor=" + isFloor);
        fp = fpEnd;
        nextEnt = -1;
        LoadBlock();
    }

    internal void PrefetchBlock()
    {
        if (nextEnt != -1)
        {
            // Already loaded
            return;
        }

        // seekExact(TermState) don't pay this cost:
        ste.InitIndexInput();
        // TODO: Could we know the number of bytes to prefetch?
        ste.@in.Prefetch(fp, 1);
    }

    /* Does initial decode of next block of terms; this
     doesn't actually decode the docFreq, totalTermFreq,
     postings details (frq/prx offset, etc.) metadata;
     it just loads them as byte[] blobs which are then
     decoded on-demand if the metadata is ever requested
     for any term in this block.  This enables terms-only
     intensive consumes (eg certain MTQs, respelling) to
     not pay the price of decoding metadata they won't
     use. */
    internal void LoadBlock()
    {
        // seekExact(TermState) don't pay this cost:
        ste.InitIndexInput();
        if (nextEnt != -1)
        {
            // Already loaded
            return;
        }

        ste.@in.Seek(fp);
        int code = ste.@in.ReadVInt();
        entCount = code >>> 1;
        if (!(entCount > 0))
            throw new InvalidOperationException();
        isLastInFloor = (code & 1) != 0;
        if (!(arc == null || (isLastInFloor || isFloor)))
            throw new InvalidOperationException("fp=" + fp + " arc=" + arc + " isFloor=" + isFloor + " isLastInFloor=" + isLastInFloor);
        long startSuffixFP = ste.@in.GetFilePointer();
        // term suffixes:
        long codeL = ste.@in.ReadVLong();
        isLeafBlock = (codeL & 0x04) != 0;
        int numSuffixBytes = (int)((codeL >>> 3));
        if (suffixBytes.Length < numSuffixBytes)
        {
            suffixBytes = new byte[ArrayUtil.Oversize(numSuffixBytes, 1)];
        }

        try
        {
            compressionAlg = CompressionAlgorithm.ByCode((int)(codeL) & 0x03);
        }
        catch (ArgumentException e)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException(e.GetMessage(), ste.@in, e);
        }

        compressionAlg.Read(ste.@in, suffixBytes, numSuffixBytes);
        suffixesReader.Reset(suffixBytes, 0, numSuffixBytes);
        int numSuffixLengthBytes = ste.@in.ReadVInt();
        allEqual = (numSuffixLengthBytes & 0x01) != 0;
        numSuffixLengthBytes >>>= 1;
        if (suffixLengthBytes.Length < numSuffixLengthBytes)
        {
            suffixLengthBytes = new byte[ArrayUtil.Oversize(numSuffixLengthBytes, 1)];
        }

        if (allEqual)
        {
            DummyArrays.Fill(suffixLengthBytes, 0, numSuffixLengthBytes, ste.@in.ReadByte());
        }
        else
        {
            ste.@in.ReadBytes(suffixLengthBytes, 0, numSuffixLengthBytes);
        }

        suffixLengthsReader.Reset(suffixLengthBytes, 0, numSuffixLengthBytes);
        totalSuffixBytes = ste.@in.GetFilePointer() - startSuffixFP;
        // stats
        int numBytes = ste.@in.ReadVInt();
        if (statBytes.Length < numBytes)
        {
            statBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ste.@in.ReadBytes(statBytes, 0, numBytes);
        statsReader.Reset(statBytes, 0, numBytes);
        statsSingletonRunLength = 0;
        metaDataUpto = 0;
        state.termBlockOrd = 0;
        nextEnt = 0;
        lastSubFP = -1;
        // metadata
        numBytes = ste.@in.ReadVInt();
        if (bytes.Length < numBytes)
        {
            bytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ste.@in.ReadBytes(bytes, 0, numBytes);
        bytesReader.Reset(bytes, 0, numBytes);
        // written one after another -- tail recurse:
        fpEnd = ste.@in.GetFilePointer();
    }

    internal void Rewind()
    {
        // Force reload:
        fp = fpOrig;
        nextEnt = -1;
        hasTerms = hasTermsOrig;
        if (isFloor)
        {
            floorDataReader.SetPosition(rewindPos);
            numFollowFloorBlocks = floorDataReader.ReadVInt();
            if (!(numFollowFloorBlocks > 0))
                throw new InvalidOperationException();
            nextFloorLabel = floorDataReader.ReadByte() & 0xff;
        }
    }

    // Decodes next entry; returns true if it's a sub-block
    public bool Next()
    {
        if (isLeafBlock)
        {
            NextLeaf();
            return false;
        }
        else
        {
            return NextNonLeaf();
        }
    }

    public void NextLeaf()
    {
        // " entCount=" + entCount);
        if (!(nextEnt != -1 && nextEnt < entCount))
            throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        suffixLength = suffixLengthsReader.ReadVInt();
        startBytePos = suffixesReader.GetPosition();
        ste.term.SetLength(prefixLength + suffixLength);
        ste.term.Grow(ste.term.Length());
        suffixesReader.ReadBytes(ste.term.Bytes(), prefixLength, suffixLength);
        ste.termExists = true;
    }

    public bool NextNonLeaf()
    {
        // + entCount + " fp=" + suffixesReader.getPosition());
        while (true)
        {
            if (nextEnt == entCount)
            {
                if (!(arc == null || (isFloor && isLastInFloor == false)))
                    throw new InvalidOperationException("isFloor=" + isFloor + " isLastInFloor=" + isLastInFloor);
                LoadNextFloorBlock();
                if (isLeafBlock)
                {
                    NextLeaf();
                    return false;
                }
                else
                {
                    continue;
                }
            }

            if (!(nextEnt != -1 && nextEnt < entCount))
                throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
            nextEnt++;
            int code = suffixLengthsReader.ReadVInt();
            suffixLength = code >>> 1;
            startBytePos = suffixesReader.GetPosition();
            ste.term.SetLength(prefixLength + suffixLength);
            ste.term.Grow(ste.term.Length());
            suffixesReader.ReadBytes(ste.term.Bytes(), prefixLength, suffixLength);
            if ((code & 1) == 0)
            {
                // A normal term
                ste.termExists = true;
                subCode = 0;
                state.termBlockOrd++;
                return false;
            }
            else
            {
                // A sub-block; make sub-FP absolute:
                ste.termExists = false;
                subCode = suffixLengthsReader.ReadVLong();
                lastSubFP = fp - subCode;
                // }
                return true;
            }
        }
    }

    // floor blocks we "typically" get
    public void ScanToFloorFrame(BytesRef target)
    {
        if (!isFloor || target.length <= prefixLength)
        {
            // }
            return;
        }

        int targetLabel = target.bytes[target.offset + prefixLength] & 0xFF;
        if (targetLabel < nextFloorLabel)
        {
            // }
            return;
        }

        if (!(numFollowFloorBlocks != 0))
            throw new InvalidOperationException();
        long newFP = fpOrig;
        while (true)
        {
            long code = floorDataReader.ReadVLong();
            newFP = fpOrig + (code >>> 1);
            hasTerms = (code & 1) != 0;
            isLastInFloor = numFollowFloorBlocks == 1;
            numFollowFloorBlocks--;
            if (isLastInFloor)
            {
                nextFloorLabel = 256;
                // }
                break;
            }
            else
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                if (targetLabel < nextFloorLabel)
                {
                    // }
                    break;
                }
            }
        }

        if (newFP != fp)
        {
            // }
            nextEnt = -1;
            fp = newFP;
        }
        else
        {
        }
    }

    public void DecodeMetaData()
    {
        // lazily catch up on metadata decode:
        int limit = GetTermBlockOrd();
        bool absolute = metaDataUpto == 0;
        if (!(limit > 0))
            throw new InvalidOperationException();
        // TODO: better API would be "jump straight to term=N"???
        while (metaDataUpto < limit)
        {
            // just skipN here:
            if (statsSingletonRunLength > 0)
            {
                state.docFreq = 1;
                state.totalTermFreq = 1;
                statsSingletonRunLength--;
            }
            else
            {
                int token = statsReader.ReadVInt();
                if ((token & 1) == 1)
                {
                    state.docFreq = 1;
                    state.totalTermFreq = 1;
                    statsSingletonRunLength = token >>> 1;
                }
                else
                {
                    state.docFreq = token >>> 1;
                    if (ste.fr.fieldInfo.GetIndexOptions() == IndexOptions.DOCS)
                    {
                        state.totalTermFreq = state.docFreq;
                    }
                    else
                    {
                        state.totalTermFreq = state.docFreq + statsReader.ReadVLong();
                    }
                }
            }

            // metadata
            ste.fr.parent.postingsReader.DecodeTerm(bytesReader, ste.fr.fieldInfo, state, absolute);
            metaDataUpto++;
            absolute = false;
        }

        state.termBlockOrd = metaDataUpto;
    }

    // Used only by assert
    private bool PrefixMatches(BytesRef target)
    {
        for (int bytePos = 0; bytePos < prefixLength; bytePos++)
        {
            if (target.bytes[target.offset + bytePos] != ste.term.ByteAt(bytePos))
            {
                return false;
            }
        }

        return true;
    }

    // startBytePos/suffix as a side effect
    public void ScanToSubBlock(long subFP)
    {
        if (!(!isLeafBlock))
            throw new InvalidOperationException();
        // assert nextEnt == 0;
        if (lastSubFP == subFP)
        {
            // if (DEBUG) System.out.println("    already positioned");
            return;
        }

        if (!(subFP < fp))
            throw new InvalidOperationException("fp=" + fp + " subFP=" + subFP);
        long targetSubCode = fp - subFP;
        // if (DEBUG) System.out.println("    targetSubCode=" + targetSubCode);
        while (true)
        {
            if (!(nextEnt < entCount))
                throw new InvalidOperationException();
            nextEnt++;
            int code = suffixLengthsReader.ReadVInt();
            suffixesReader.SkipBytes(code >>> 1);
            if ((code & 1) != 0)
            {
                long subCode = suffixLengthsReader.ReadVLong();
                if (targetSubCode == subCode)
                {
                    // if (DEBUG) System.out.println("        match!");
                    lastSubFP = subFP;
                    return;
                }
            }
            else
            {
                state.termBlockOrd++;
            }
        }
    }

    // NOTE: sets startBytePos/suffix as a side effect
    public Org.Apache.Lucene.Index.TermsEnum.SeekStatus ScanToTerm(BytesRef target, bool exactOnly)
    {
        if (isLeafBlock)
        {
            if (allEqual)
            {
                return BinarySearchTermLeaf(target, exactOnly);
            }
            else
            {
                return ScanToTermLeaf(target, exactOnly);
            }
        }
        else
        {
            return ScanToTermNonLeaf(target, exactOnly);
        }
    }

    private int startBytePos;
    private int suffixLength;
    private long subCode;
    internal CompressionAlgorithm compressionAlg = CompressionAlgorithm.NO_COMPRESSION;
    // scan the entries to check if the suffix matches.
    public Org.Apache.Lucene.Index.TermsEnum.SeekStatus ScanToTermLeaf(BytesRef target, bool exactOnly)
    {
        if (!(nextEnt != -1))
            throw new InvalidOperationException();
        ste.termExists = true;
        subCode = 0;
        if (nextEnt == entCount)
        {
            if (exactOnly)
            {
                FillTerm();
            }

            return SeekStatus.END;
        }

        if (!(PrefixMatches(target)))
            throw new InvalidOperationException();
        // Loop over each entry (term or sub-block) in this block:
        do
        {
            nextEnt++;
            suffixLength = suffixLengthsReader.ReadVInt();
            startBytePos = suffixesReader.GetPosition();
            suffixesReader.SkipBytes(suffixLength);
            // Compare suffix and target.
            int cmp = DummyArrays.CompareUnsigned(suffixBytes, startBytePos, startBytePos + suffixLength, target.bytes, target.offset + prefixLength, target.offset + target.length);
            if (cmp < 0)
            {
            }
            else if (cmp > 0)
            {
                // return NOT_FOUND:
                FillTerm();
                // if (DEBUG) System.out.println("        not found");
                return SeekStatus.NOT_FOUND;
            }
            else
            {
                FillTerm();
                // if (DEBUG) System.out.println("        found!");
                return SeekStatus.FOUND;
            }
        }
        while (nextEnt < entCount);
        // if (DEBUG) System.out.println("      block end");
        if (exactOnly)
        {
            FillTerm();
        }

        // frame here
        return SeekStatus.END;
    }

    // we binary search the entries to check if the suffix matches.
    public Org.Apache.Lucene.Index.TermsEnum.SeekStatus BinarySearchTermLeaf(BytesRef target, bool exactOnly)
    {
        if (!(nextEnt != -1))
            throw new InvalidOperationException();
        ste.termExists = true;
        subCode = 0;
        if (nextEnt == entCount)
        {
            if (exactOnly)
            {
                FillTerm();
            }

            return SeekStatus.END;
        }

        if (!(PrefixMatches(target)))
            throw new InvalidOperationException();
        suffixLength = suffixLengthsReader.ReadVInt();
        // But we need to keep the same status with scanToTermLeaf.
        int start = nextEnt;
        int end = entCount - 1;
        // Binary search the entries (terms) in this leaf block:
        int cmp = 0;
        while (start <= end)
        {
            int mid = (start + end) >>> 1;
            nextEnt = mid + 1;
            startBytePos = mid * suffixLength;
            // Compare suffix and target.
            cmp = DummyArrays.CompareUnsigned(suffixBytes, startBytePos, startBytePos + suffixLength, target.bytes, target.offset + prefixLength, target.offset + target.length);
            if (cmp < 0)
            {
                start = mid + 1;
            }
            else if (cmp > 0)
            {
                end = mid - 1;
            }
            else
            {
                // Exact match!
                suffixesReader.SetPosition(startBytePos + suffixLength);
                FillTerm();
                // if (DEBUG) System.out.println("        found!");
                return SeekStatus.FOUND;
            }
        }

        // if (DEBUG) System.out.println("      block end");
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus seekStatus;
        if (end < entCount - 1)
        {
            seekStatus = SeekStatus.NOT_FOUND;
            // We need to advance to the greater term.
            if (cmp < 0)
            {
                startBytePos += suffixLength;
                nextEnt++;
            }

            suffixesReader.SetPosition(startBytePos + suffixLength);
            FillTerm();
        }
        else
        {
            seekStatus = SeekStatus.END;
            suffixesReader.SetPosition(startBytePos + suffixLength);
            if (exactOnly)
            {
                FillTerm();
            }
        }

        // frame here
        return seekStatus;
    }

    // scan the entries to check if the suffix matches.
    public Org.Apache.Lucene.Index.TermsEnum.SeekStatus ScanToTermNonLeaf(BytesRef target, bool exactOnly)
    {
        if (!(nextEnt != -1))
            throw new InvalidOperationException();
        if (nextEnt == entCount)
        {
            if (exactOnly)
            {
                FillTerm();
                ste.termExists = subCode == 0;
            }

            return SeekStatus.END;
        }

        if (!(PrefixMatches(target)))
            throw new InvalidOperationException();
        // Loop over each entry (term or sub-block) in this block:
        while (nextEnt < entCount)
        {
            nextEnt++;
            int code = suffixLengthsReader.ReadVInt();
            suffixLength = code >>> 1;
            startBytePos = suffixesReader.GetPosition();
            suffixesReader.SkipBytes(suffixLength);
            ste.termExists = (code & 1) == 0;
            if (ste.termExists)
            {
                state.termBlockOrd++;
                subCode = 0;
            }
            else
            {
                subCode = suffixLengthsReader.ReadVLong();
                lastSubFP = fp - subCode;
            }

            // Compare suffix and target.
            int cmp = DummyArrays.CompareUnsigned(suffixBytes, startBytePos, startBytePos + suffixLength, target.bytes, target.offset + prefixLength, target.offset + target.length);
            if (cmp < 0)
            {
            }
            else if (cmp > 0)
            {
                // return NOT_FOUND:
                FillTerm();
                if (!exactOnly && !ste.termExists)
                {
                    // sub-frame(s):
                    ste.currentFrame = ste.PushFrame(null, ste.currentFrame.lastSubFP, prefixLength + suffixLength);
                    ste.currentFrame.LoadBlock();
                    while (ste.currentFrame.Next())
                    {
                        ste.currentFrame = ste.PushFrame(null, ste.currentFrame.lastSubFP, ste.term.Length());
                        ste.currentFrame.LoadBlock();
                    }
                }

                // if (DEBUG) System.out.println("        not found");
                return SeekStatus.NOT_FOUND;
            }
            else
            {
                if (!(ste.termExists))
                    throw new InvalidOperationException();
                FillTerm();
                // if (DEBUG) System.out.println("        found!");
                return SeekStatus.FOUND;
            }
        }

        // if (DEBUG) System.out.println("      block end");
        if (exactOnly)
        {
            FillTerm();
        }

        // frame here
        return SeekStatus.END;
    }

    private void FillTerm()
    {
        int termLength = prefixLength + suffixLength;
        ste.term.SetLength(termLength);
        ste.term.Grow(termLength);
        Array.Copy(suffixBytes, startBytePos, ste.term.Bytes(), prefixLength, suffixLength);
    }
}