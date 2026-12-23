using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.TermsEnum;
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

namespace Lucene.Codecs.Lucene103.Blocktree;
internal sealed class SegmentTermsEnumFrame
{
    // Our index in stack[]:
    internal readonly int ord;
    internal bool hasTerms;
    internal bool hasTermsOrig;
    internal bool isFloor;
    internal TrieReader.Node node;
    // static boolean DEBUG = BlockTreeTermsWriter.DEBUG;
    // File pointer where this block was loaded from
    internal long fp;
    internal long fpOrig;
    internal long fpEnd;
    // for stats
    internal long totalSuffixBytes;
    internal byte[] suffixBytes;
    internal ByteArrayDataInput suffixesReader;
    internal byte[] suffixLengthBytes;
    internal readonly ByteArrayDataInput suffixLengthsReader;
    internal byte[] statBytes;
    internal int statsSingletonRunLength = 0;
    internal ByteArrayDataInput statsReader;
    internal long rewindPos;
    internal long floorDataPos;
    internal IndexInput floorDataReader;
    // Length of prefix shared by all terms in this block
    internal int prefixLength;
    // Number of entries (term or sub-block) in this block
    internal int entCount;
    // Which term we will next read, or -1 if the block
    // isn't loaded yet
    internal int nextEnt;
    // True if this block is either not a floor block,
    // or, it's the last sub-block of a floor block
    internal bool isLastInFloor;
    // True if all entries are terms
    internal bool isLeafBlock;
    // True if all entries have the same length.
    internal bool allEqual;
    internal long lastSubFP;
    internal int nextFloorLabel;
    internal int numFollowFloorBlocks;
    // Next term to decode metaData; we decode metaData
    // lazily so that scanning to find the matching term is
    // fast and only if you find a match and app wants the
    // stats or docs/positions enums, will we decode the
    // metaData
    internal int metaDataUpto;
    internal readonly BlockTermState state;
    // metadata buffer
    internal byte[] bytes;
    internal ByteArrayDataInput bytesReader;
    private readonly SegmentTermsEnum ste;
    public SegmentTermsEnumFrame(SegmentTermsEnum ste, int ord)
    {
        this.ste = ste;
        this.ord = ord;
        this.state = ste.fr.parent.postingsReader.NewTermState();
        this.state.totalTermFreq = -1;
        suffixLengthsReader = new ByteArrayDataInput();
    }

    public void SetFloorData(IndexInput @in)
    {
        floorDataReader = @in;
        rewindPos = @in.GetFilePointer();
        numFollowFloorBlocks = @in.ReadVInt();
        nextFloorLabel = @in.ReadByte() & 0xff;
        floorDataPos = @in.GetFilePointer(); // if (DEBUG) {
    // System.out.println("    setFloorData fpOrig=" + fpOrig + " bytes=" + new
    // BytesRef(source.bytes, source.offset + in.getPosition(), numBytes) + " numFollowFloorBlocks="
    // + numFollowFloorBlocks + " nextFloorLabel=" + toHex(nextFloorLabel));
    // }
    }

    public int GetTermBlockOrd()
    {
        return isLeafBlock ? nextEnt : state.termBlockOrd;
    }

    internal void LoadNextFloorBlock()
    {
        // if (DEBUG) {
        // System.out.println("    loadNextFloorBlock fp=" + fp + " fpEnd=" + fpEnd);
        // }
        if (Asserts.Enabled && !(node == null || isFloor))
            throw new InvalidOperationException("node=" + node + " isFloor=" + isFloor);
        fp = fpEnd;
        nextEnt = -1;
        LoadBlock();
    }

    internal bool PrefetchBlock()
    {
        if (nextEnt != -1)
        {
            // Already loaded
            return false;
        }

        // Clone the IndexInput lazily, so that consumers
        // that just pull a TermsEnum to
        // seekExact(TermState) don't pay this cost:
        ste.InitIndexInput();
        // TODO: Could we know the number of bytes to prefetch?
        return ste.@in.Prefetch(fp, 1);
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
        // Clone the IndexInput lazily, so that consumers
        // that just pull a TermsEnum to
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
        if (Asserts.Enabled && !(entCount > 0))
            throw new InvalidOperationException("entCount>0");
        isLastInFloor = (code & 1) != 0;
        if (Asserts.Enabled && !(node == null || (isLastInFloor || isFloor)))
            throw new InvalidOperationException("fp=" + fp + " node=" + node + " isFloor=" + isFloor + " isLastInFloor=" + isLastInFloor);
        long startSuffixFP = ste.@in.GetFilePointer();
        // term suffixes:
        long codeL = ste.@in.ReadVLong();
        isLeafBlock = (codeL & 0x04L) != 0;
        int numSuffixBytes = (int)((codeL >>> 3));
        if (suffixBytes == null || suffixBytes.Length < numSuffixBytes)
        {
            suffixBytes = new byte[ArrayUtil.Oversize(numSuffixBytes, 1)];
        }

        try
        {
            compressionAlg = CompressionAlgorithmStatics.ByCode((int)(codeL) & 0x03);
        }
        catch (ArgumentException e)
        {
            throw new Lucene.Index.CorruptIndexException(e.GetMessage(), ste.@in, e);
        }

        compressionAlg.Read(ste.@in, suffixBytes, numSuffixBytes);
        if (suffixesReader == null)
        {
            suffixesReader = new ByteArrayDataInput(suffixBytes, 0, numSuffixBytes);
        }
        else
        {
            suffixesReader.Reset(suffixBytes, 0, numSuffixBytes);
        }

        int numSuffixLengthBytes = ste.@in.ReadVInt();
        allEqual = (numSuffixLengthBytes & 0x01) != 0;
        numSuffixLengthBytes >>>= 1;
        if (suffixLengthBytes == null || suffixLengthBytes.Length < numSuffixLengthBytes)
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
        /*if (DEBUG) {
         if (node == null) {
         System.out.println("    loadBlock (next) fp=" + fp + " entCount=" + entCount + " prefixLen=" + prefix + " isLastInFloor=" + isLastInFloor + " leaf?=" + isLeafBlock);
         } else {
         System.out.println("    loadBlock (seek) fp=" + fp + " entCount=" + entCount + " prefixLen=" + prefix + " hasTerms?=" + hasTerms + " isFloor?=" + isFloor + " isLastInFloor=" + isLastInFloor + " leaf?=" + isLeafBlock);
         }
         }*/
        // stats
        int numBytes = ste.@in.ReadVInt();
        if (statBytes == null || statBytes.Length < numBytes)
        {
            statBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ste.@in.ReadBytes(statBytes, 0, numBytes);
        if (statsReader == null)
        {
            statsReader = new ByteArrayDataInput(statBytes, 0, numBytes);
        }
        else
        {
            statsReader.Reset(statBytes, 0, numBytes);
        }

        statsSingletonRunLength = 0;
        metaDataUpto = 0;
        state.termBlockOrd = 0;
        nextEnt = 0;
        lastSubFP = -1;
        // TODO: we could skip this if !hasTerms; but
        // that's rare so won't help much
        // metadata
        numBytes = ste.@in.ReadVInt();
        if (bytes == null || bytes.Length < numBytes)
        {
            bytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ste.@in.ReadBytes(bytes, 0, numBytes);
        if (bytesReader == null)
        {
            bytesReader = new ByteArrayDataInput(bytes, 0, numBytes);
        }
        else
        {
            bytesReader.Reset(bytes, 0, numBytes);
        }

        // Sub-blocks of a single floor block are always
        // written one after another -- tail recurse:
        fpEnd = ste.@in.GetFilePointer(); // if (DEBUG) {
                                          //   System.out.println("      fpEnd=" + fpEnd);
                                          // }
    }

    internal void Rewind()
    {
        // Force reload:
        fp = fpOrig;
        nextEnt = -1;
        hasTerms = hasTermsOrig;
        if (isFloor)
        {
            floorDataReader.Seek(rewindPos);
            numFollowFloorBlocks = floorDataReader.ReadVInt();
            if (Asserts.Enabled && !(numFollowFloorBlocks > 0))
                throw new InvalidOperationException("numFollowFloorBlocks>0");
            nextFloorLabel = floorDataReader.ReadByte() & 0xff;
            floorDataPos = floorDataReader.GetFilePointer();
        } /*
    //System.out.println("rewind");
    // Keeps the block loaded, but rewinds its state:
    if (nextEnt > 0 || fp != fpOrig) {
    if (DEBUG) {
    System.out.println("      rewind frame ord=" + ord + " fpOrig=" + fpOrig + " fp=" + fp + " hasTerms?=" + hasTerms + " isFloor?=" + isFloor + " nextEnt=" + nextEnt + " prefixLen=" + prefix);
    }
    if (fp != fpOrig) {
    fp = fpOrig;
    nextEnt = -1;
    } else {
    nextEnt = 0;
    }
    hasTerms = hasTermsOrig;
    if (isFloor) {
    floorDataReader.rewind();
    numFollowFloorBlocks = floorDataReader.readVInt();
    nextFloorLabel = floorDataReader.readByte() & 0xff;
    }
    assert suffixBytes != null;
    suffixesReader.rewind();
    assert statBytes != null;
    statsReader.rewind();
    metaDataUpto = 0;
    state.termBlockOrd = 0;
    // TODO: skip this if !hasTerms?  Then postings
    // impl wouldn't have to write useless 0 byte
    postingsReader.resetTermsBlock(fieldInfo, state);
    lastSubFP = -1;
    } else if (DEBUG) {
    System.out.println("      skip rewind fp=" + fp + " fpOrig=" + fpOrig + " nextEnt=" + nextEnt + " ord=" + ord);
    }
    */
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
        // if (DEBUG) System.out.println("  frame.next ord=" + ord + " nextEnt=" + nextEnt +
        // " entCount=" + entCount);
        if (Asserts.Enabled && !(nextEnt != -1 && nextEnt < entCount))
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
        // if (DEBUG) System.out.println("  stef.next ord=" + ord + " nextEnt=" + nextEnt + " entCount="
        // + entCount + " fp=" + suffixesReader.getPosition());
        while (true)
        {
            if (nextEnt == entCount)
            {
                if (Asserts.Enabled && !(node == null || (isFloor && isLastInFloor == false)))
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

            if (Asserts.Enabled && !(nextEnt != -1 && nextEnt < entCount))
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
                // if (DEBUG) {
                // System.out.println("    lastSubFP=" + lastSubFP);
                // }
                return true;
            }
        }
    }

    // TODO: make this array'd so we can do bin search?
    // likely not worth it?  need to measure how many
    // floor blocks we "typically" get
    public void ScanToFloorFrame(BytesRef target)
    {
        if (!isFloor || target.length <= prefixLength)
        {
            // if (DEBUG) {
            //   System.out.println("    scanToFloorFrame skip: isFloor=" + isFloor + " target.length=" +
            // target.length + " vs prefix=" + prefix);
            // }
            return;
        }

        int targetLabel = target.bytes[target.offset + prefixLength] & 0xFF;
        if (targetLabel < nextFloorLabel)
        {
            // if (DEBUG) {
            //   System.out.println("      already on correct block");
            // }
            return;
        }

        if (Asserts.Enabled && !(numFollowFloorBlocks != 0))
            throw new InvalidOperationException("numFollowFloorBlocks!=0");
        long newFP = fpOrig;
        floorDataReader.Seek(floorDataPos);
        while (true)
        {
            long code = floorDataReader.ReadVLong();
            newFP = fpOrig + (code >>> 1);
            hasTerms = (code & 1L) != 0;
            isLastInFloor = numFollowFloorBlocks == 1;
            numFollowFloorBlocks--;
            if (isLastInFloor)
            {
                nextFloorLabel = 256;
                // if (DEBUG) {
                //   System.out.println("        stop!  last block nextFloorLabel=" +
                // toHex(nextFloorLabel));
                // }
                break;
            }
            else
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                if (targetLabel < nextFloorLabel)
                {
                    // if (DEBUG) {
                    //   System.out.println("        stop!  nextFloorLabel=" + toHex(nextFloorLabel));
                    // }
                    break;
                }
            }
        }

        floorDataPos = floorDataReader.GetFilePointer();
        if (newFP != fp)
        {
            // Force re-load of the block:
            // if (DEBUG) {
            //   System.out.println("      force switch to fp=" + newFP + " oldFP=" + fp);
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
        // if (DEBUG) System.out.println("\nBTTR.decodeMetadata seg=" + segment + " mdUpto=" +
        // metaDataUpto + " vs termBlockOrd=" + state.termBlockOrd);
        // lazily catch up on metadata decode:
        int limit = GetTermBlockOrd();
        bool absolute = metaDataUpto == 0;
        if (Asserts.Enabled && !(limit > 0))
            throw new InvalidOperationException("limit>0");
        // TODO: better API would be "jump straight to term=N"???
        while (metaDataUpto < limit)
        {
            // TODO: we could make "tiers" of metadata, ie,
            // decode docFreq/totalTF but don't decode postings
            // metadata; this way caller could get
            // docFreq/totalTF w/o paying decode cost for
            // postings
            // TODO: if docFreq were bulk decoded we could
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

    // Scans to sub-block that has this target fp; only
    // called by next(); NOTE: does not set
    // startBytePos/suffix as a side effect
    public void ScanToSubBlock(long subFP)
    {
        if (Asserts.Enabled && !(!isLeafBlock))
            throw new InvalidOperationException("!isLeafBlock");
        // if (DEBUG) System.out.println("  scanToSubBlock fp=" + fp + " subFP=" + subFP + " entCount="
        // + entCount + " lastSubFP=" + lastSubFP);
        // assert nextEnt == 0;
        if (lastSubFP == subFP)
        {
            // if (DEBUG) System.out.println("    already positioned");
            return;
        }

        if (Asserts.Enabled && !(subFP < fp))
            throw new InvalidOperationException("fp=" + fp + " subFP=" + subFP);
        long targetSubCode = fp - subFP;
        // if (DEBUG) System.out.println("    targetSubCode=" + targetSubCode);
        while (true)
        {
            if (Asserts.Enabled && !(nextEnt < entCount))
                throw new InvalidOperationException("nextEnt<entCount");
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
    public Lucene.Index.TermsEnum.SeekStatus ScanToTerm(BytesRef target, bool exactOnly)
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
    // Target's prefix matches this block's prefix; we
    // scan the entries to check if the suffix matches.
    public Lucene.Index.TermsEnum.SeekStatus ScanToTermLeaf(BytesRef target, bool exactOnly)
    {
        if (Asserts.Enabled && !(nextEnt != -1))
            throw new InvalidOperationException("nextEnt!=-1");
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

        if (Asserts.Enabled && !(PrefixMatches(target)))
            throw new InvalidOperationException("PrefixMatches(target)");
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
                // Done!  Current entry is after target --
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
        // It is possible (and OK) that terms index pointed us
        // at this block, but, we scanned the entire block and
        // did not find the term to position to.  This happens
        // when the target is after the last term in the block
        // (but, before the next term in the index).  EG
        // target could be foozzz, and terms index pointed us
        // to the foo* block, but the last term in this block
        // was fooz (and, eg, first term in the next block will
        // bee fop).
        // if (DEBUG) System.out.println("      block end");
        if (exactOnly)
        {
            FillTerm();
        }

        // TODO: not consistent that in the
        // not-exact case we don't next() into the next
        // frame here
        return SeekStatus.END;
    }

    // Target's prefix matches this block's prefix;
    // And all suffixes have the same length in this block,
    // we binary search the entries to check if the suffix matches.
    public Lucene.Index.TermsEnum.SeekStatus BinarySearchTermLeaf(BytesRef target, bool exactOnly)
    {
        if (Asserts.Enabled && !(nextEnt != -1))
            throw new InvalidOperationException("nextEnt!=-1");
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

        if (Asserts.Enabled && !(PrefixMatches(target)))
            throw new InvalidOperationException("PrefixMatches(target)");
        suffixLength = suffixLengthsReader.ReadVInt();
        // TODO early terminate when target length unequals suffix + prefix.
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

        // It is possible (and OK) that terms index pointed us
        // at this block, but, we searched the entire block and
        // did not find the term to position to.  This happens
        // when the target is after the last term in the block
        // (but, before the next term in the index).  EG
        // target could be foozzz, and terms index pointed us
        // to the foo* block, but the last term in this block
        // was fooz (and, eg, first term in the next block will
        // bee fop).
        // if (DEBUG) System.out.println("      block end");
        Lucene.Index.TermsEnum.SeekStatus seekStatus;
        if (end < entCount - 1)
        {
            seekStatus = SeekStatus.NOT_FOUND;
            // If binary search ended at the less term, and greater term exists.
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

        // TODO: not consistent that in the
        // not-exact case we don't next() into the next
        // frame here
        return seekStatus;
    }

    // Target's prefix matches this block's prefix; we
    // scan the entries to check if the suffix matches.
    public Lucene.Index.TermsEnum.SeekStatus ScanToTermNonLeaf(BytesRef target, bool exactOnly)
    {
        if (Asserts.Enabled && !(nextEnt != -1))
            throw new InvalidOperationException("nextEnt!=-1");
        if (nextEnt == entCount)
        {
            if (exactOnly)
            {
                FillTerm();
                ste.termExists = subCode == 0;
            }

            return SeekStatus.END;
        }

        if (Asserts.Enabled && !(PrefixMatches(target)))
            throw new InvalidOperationException("PrefixMatches(target)");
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
                // Done!  Current entry is after target --
                // return NOT_FOUND:
                FillTerm();
                if (!exactOnly && !ste.termExists)
                {
                    // System.out.println("  now pushFrame");
                    // TODO this
                    // We are on a sub-block, and caller wants
                    // us to position to the next term after
                    // the target, so we must recurse into the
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
                if (Asserts.Enabled && !(ste.termExists))
                    throw new InvalidOperationException("ste.termExists");
                FillTerm();
                // if (DEBUG) System.out.println("        found!");
                return SeekStatus.FOUND;
            }
        }

        // It is possible (and OK) that terms index pointed us
        // at this block, but, we scanned the entire block and
        // did not find the term to position to.  This happens
        // when the target is after the last term in the block
        // (but, before the next term in the index).  EG
        // target could be foozzz, and terms index pointed us
        // to the foo* block, but the last term in this block
        // was fooz (and, eg, first term in the next block will
        // bee fop).
        // if (DEBUG) System.out.println("      block end");
        if (exactOnly)
        {
            FillTerm();
        }

        // TODO: not consistent that in the
        // not-exact case we don't next() into the next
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