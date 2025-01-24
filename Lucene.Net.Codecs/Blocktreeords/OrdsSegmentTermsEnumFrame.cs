using Org.Apache.Lucene.Codecs;
using static Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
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

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
internal sealed class OrdsSegmentTermsEnumFrame
{
    // Our index in stack[]:
    internal readonly int ord;
    internal bool hasTerms;
    internal bool hasTermsOrig;
    internal bool isFloor;
    internal FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
    // File pointer where this block was loaded from
    internal long fp;
    internal long fpOrig;
    internal long fpEnd;
    internal byte[] suffixBytes = new byte[128];
    internal readonly ByteArrayDataInput suffixesReader = new ByteArrayDataInput();
    internal byte[] statBytes = new byte[64];
    internal readonly ByteArrayDataInput statsReader = new ByteArrayDataInput();
    internal byte[] floorData = new byte[32];
    internal readonly ByteArrayDataInput floorDataReader = new ByteArrayDataInput();
    // Length of prefix shared by all terms in this block
    internal int prefix;
    // Number of entries (term or sub-block) in this block
    internal int entCount;
    // isn't loaded yet
    internal int nextEnt;
    // Starting termOrd for this frame, used to reset termOrd in rewind()
    internal long termOrdOrig;
    // 1 + ordinal of the current term
    internal long termOrd;
    // or, it's the last sub-block of a floor block
    internal bool isLastInFloor;
    // True if all entries are terms
    internal bool isLeafBlock;
    internal long lastSubFP;
    // Starting byte of next floor block:
    internal int nextFloorLabel;
    // Starting termOrd of next floor block:
    internal long nextFloorTermOrd;
    internal int numFollowFloorBlocks;
    // metaData
    internal int metaDataUpto;
    internal readonly BlockTermState state;
    // metadata
    public byte[] bytes;
    internal ByteArrayDataInput bytesReader;
    private readonly OrdsSegmentTermsEnum ste;
    public OrdsSegmentTermsEnumFrame(OrdsSegmentTermsEnum ste, int ord)
    {
        this.ste = ste;
        this.ord = ord;
        this.state = ste.fr.parent.postingsReader.NewTermState();
        this.state.totalTermFreq = -1;
    }

    public void SetFloorData(ByteArrayDataInput @in, BytesRef source)
    {
        int numBytes = source.length - (@in.GetPosition() - source.offset);
        if (!(numBytes > 0))
            throw new InvalidOperationException();
        if (numBytes > floorData.Length)
        {
            floorData = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        Array.Copy(source.bytes, source.offset + @in.GetPosition(), floorData, 0, numBytes);
        floorDataReader.Reset(floorData, 0, numBytes);
        numFollowFloorBlocks = floorDataReader.ReadVInt();
        nextFloorLabel = floorDataReader.ReadByte() & 0xff;
        nextFloorTermOrd = termOrdOrig + floorDataReader.ReadVLong();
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
        // NOTE: we don't need to touch termOrd here, because we fully scanned this current frame
        fp = fpEnd;
        nextEnt = -1;
        LoadBlock();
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
            throw new InvalidOperationException();
        // term suffixes:
        code = ste.@in.ReadVInt();
        isLeafBlock = (code & 1) != 0;
        int numBytes = code >>> 1;
        if (suffixBytes.Length < numBytes)
        {
            suffixBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ste.@in.ReadBytes(suffixBytes, 0, numBytes);
        suffixesReader.Reset(suffixBytes, 0, numBytes);
        // stats
        numBytes = ste.@in.ReadVInt();
        if (statBytes.Length < numBytes)
        {
            statBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        // System.out.println("READ stats numBytes=" + numBytes + " fp=" + ste.in.getFilePointer());
        ste.@in.ReadBytes(statBytes, 0, numBytes);
        statsReader.Reset(statBytes, 0, numBytes);
        metaDataUpto = 0;
        state.termBlockOrd = 0;
        nextEnt = 0;
        lastSubFP = -1;
        // metadata
        numBytes = ste.@in.ReadVInt();
        if (bytes == null)
        {
            bytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
            bytesReader = new ByteArrayDataInput();
        }
        else if (bytes.Length < numBytes)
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
        termOrd = termOrdOrig;
        nextEnt = -1;
        hasTerms = hasTermsOrig;
        if (isFloor)
        {
            floorDataReader.Rewind();
            numFollowFloorBlocks = floorDataReader.ReadVInt();
            if (!(numFollowFloorBlocks > 0))
                throw new InvalidOperationException();
            nextFloorLabel = floorDataReader.ReadByte() & 0xff;
            nextFloorTermOrd = termOrdOrig + floorDataReader.ReadVLong();
        }
    }

    public bool Next()
    {
        return isLeafBlock ? NextLeaf() : NextNonLeaf();
    }

    // Decodes next entry; returns true if it's a sub-block
    public bool NextLeaf()
    {
        // " entCount=" + entCount);
        if (!(nextEnt != -1 && nextEnt < entCount))
            throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp + " termOrd=" + termOrd);
        nextEnt++;
        termOrd++;
        suffix = suffixesReader.ReadVInt();
        startBytePos = suffixesReader.GetPosition();
        ste.term.SetLength(prefix + suffix);
        ste.term.Grow(ste.term.Length());
        suffixesReader.ReadBytes(ste.term.Bytes(), prefix, suffix);
        // A normal term
        ste.termExists = true;
        return false;
    }

    public bool NextNonLeaf()
    {
        // " entCount=" + entCount);
        if (!(nextEnt != -1 && nextEnt < entCount))
            throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        int code = suffixesReader.ReadVInt();
        suffix = code >>> 1;
        startBytePos = suffixesReader.GetPosition();
        ste.term.SetLength(prefix + suffix);
        ste.term.Grow(ste.term.Length());
        suffixesReader.ReadBytes(ste.term.Bytes(), prefix, suffix);
        if ((code & 1) == 0)
        {
            // A normal term
            ste.termExists = true;
            subCode = 0;
            state.termBlockOrd++;
            termOrd++;
            return false;
        }
        else
        {
            // A sub-block; make sub-FP absolute:
            ste.termExists = false;
            subCode = suffixesReader.ReadVLong();
            termOrd += suffixesReader.ReadVLong();
            lastSubFP = fp - subCode;
            // }
            return true;
        }
    }

    // floor blocks we "typically" get
    public void ScanToFloorFrame(BytesRef target)
    {
        if (!isFloor || target.length <= prefix)
        {
            //  }
            return;
        }

        int targetLabel = target.bytes[target.offset + prefix] & 0xFF;
        if (targetLabel < nextFloorLabel)
        {
            //  }
            return;
        }

        if (!(numFollowFloorBlocks != 0))
            throw new InvalidOperationException();
        long newFP = fpOrig;
        long lastFloorTermOrd = nextFloorTermOrd;
        while (true)
        {
            long code = floorDataReader.ReadVLong();
            newFP = fpOrig + (code >>> 1);
            hasTerms = (code & 1) != 0;
            isLastInFloor = numFollowFloorBlocks == 1;
            numFollowFloorBlocks--;
            lastFloorTermOrd = nextFloorTermOrd;
            if (isLastInFloor)
            {
                nextFloorLabel = 256;
                nextFloorTermOrd = long.MaxValue;
                //  }
                break;
            }
            else
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                nextFloorTermOrd += floorDataReader.ReadVLong();
                // System.out.println("  scanToFloorFrame: nextFloorTermOrd=" + nextFloorTermOrd);
                if (targetLabel < nextFloorLabel)
                {
                    //  }
                    break;
                }
            }
        }

        if (newFP != fp)
        {
            //  }
            nextEnt = -1;
            termOrd = lastFloorTermOrd;
            fp = newFP;
        }
        else
        {
        }
    }

    // floor blocks we "typically" get
    public void ScanToFloorFrame(long targetOrd)
    {
        if (!isFloor || targetOrd < nextFloorTermOrd)
        {
            return;
        }

        if (!(numFollowFloorBlocks != 0))
            throw new InvalidOperationException();
        long lastFloorTermOrd = nextFloorTermOrd;
        long newFP = fpOrig;
        while (true)
        {
            long code = floorDataReader.ReadVLong();
            newFP = fpOrig + (code >>> 1);
            hasTerms = (code & 1) != 0;
            isLastInFloor = numFollowFloorBlocks == 1;
            numFollowFloorBlocks--;
            lastFloorTermOrd = nextFloorTermOrd;
            if (isLastInFloor)
            {
                nextFloorLabel = 256;
                nextFloorTermOrd = long.MaxValue;
                //  }
                break;
            }
            else
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                nextFloorTermOrd += floorDataReader.ReadVLong();
                if (targetOrd < nextFloorTermOrd)
                {
                    //  }
                    break;
                }
            }
        }

        if (newFP != fp)
        {
            //  }
            nextEnt = -1;
            termOrd = lastFloorTermOrd;
            fp = newFP;
        }
        else
        {
        }
    }

    public void DecodeMetaData()
    {
        if (!(nextEnt >= 0))
            throw new InvalidOperationException();
        // lazily catch up on metadata decode:
        int limit = GetTermBlockOrd();
        bool absolute = metaDataUpto == 0;
        if (!(limit > 0))
            throw new InvalidOperationException("limit=" + limit + " isLeafBlock=" + isLeafBlock + " nextEnt=" + nextEnt);
        // TODO: better API would be "jump straight to term=N"???
        while (metaDataUpto < limit)
        {
            // stats
            state.docFreq = statsReader.ReadVInt();
            // if (DEBUG) System.out.println("    dF=" + state.docFreq);
            if (ste.fr.fieldInfo.GetIndexOptions() == IndexOptions.DOCS)
            {
                // all tf values are 1
                state.totalTermFreq = state.docFreq;
            }
            else
            {
                state.totalTermFreq = state.docFreq + statsReader.ReadVLong();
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
        for (int bytePos = 0; bytePos < prefix; bytePos++)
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
            int code = suffixesReader.ReadVInt();
            suffixesReader.SkipBytes(isLeafBlock ? code : code >>> 1);
            // ((code&1)==1));
            if ((code & 1) != 0)
            {
                long subCode = suffixesReader.ReadVLong();
                termOrd += suffixesReader.ReadVLong();
                // if (DEBUG) System.out.println("      subCode=" + subCode);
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
                termOrd++;
            }
        }
    }

    // NOTE: sets startBytePos/suffix as a side effect
    public Org.Apache.Lucene.Index.TermsEnum.SeekStatus ScanToTerm(BytesRef target, bool exactOnly)
    {
        return isLeafBlock ? ScanToTermLeaf(target, exactOnly) : ScanToTermNonLeaf(target, exactOnly);
    }

    private int startBytePos;
    private int suffix;
    private long subCode;
    // scan the entries check if the suffix matches.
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
        // nextTerm: while(nextEnt < entCount) {
        nextTerm:
            while (true)
            {
                nextEnt++;
                termOrd++;
                suffix = suffixesReader.ReadVInt();
                int termLen = prefix + suffix;
                startBytePos = suffixesReader.GetPosition();
                suffixesReader.SkipBytes(suffix);
                int targetLimit = target.offset + (target.length < termLen ? target.length : termLen);
                int targetPos = target.offset + prefix;
                // the target
                int bytePos = startBytePos;
                while (true)
                {
                    int cmp;
                    bool stop;
                    if (targetPos < targetLimit)
                    {
                        cmp = (suffixBytes[bytePos++] & 0xFF) - (target.bytes[targetPos++] & 0xFF);
                        stop = false;
                    }
                    else
                    {
                        if (!(targetPos == targetLimit))
                            throw new InvalidOperationException();
                        cmp = termLen - target.length;
                        stop = true;
                    }

                    if (cmp < 0)
                    {
                        if (nextEnt == entCount)
                        {
                            if (exactOnly)
                            {
                                FillTerm();
                            }

                            // We are done scanning this block
                            break;
                        }
                        else
                        {
                            continue;
                        }
                    }
                    else if (cmp > 0)
                    {
                        // return NOT_FOUND:
                        FillTerm();
                        // if (DEBUG) System.out.println("        not found");
                        return SeekStatus.NOT_FOUND;
                    }
                    else if (stop)
                    {
                        if (!(ste.termExists))
                            throw new InvalidOperationException();
                        FillTerm();
                        // if (DEBUG) System.out.println("        found!");
                        return SeekStatus.FOUND;
                    }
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

    // scan the entries check if the suffix matches.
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
        // nextTerm: while(nextEnt < entCount) {
        nextTerm:
            while (true)
            {
                nextEnt++;
                int code = suffixesReader.ReadVInt();
                suffix = code >>> 1;
                ste.termExists = (code & 1) == 0;
                int termLen = prefix + suffix;
                startBytePos = suffixesReader.GetPosition();
                suffixesReader.SkipBytes(suffix);
                // Must save ord before we skip over a sub-block in case we push, below:
                long prevTermOrd = termOrd;
                if (ste.termExists)
                {
                    state.termBlockOrd++;
                    termOrd++;
                    subCode = 0;
                }
                else
                {
                    subCode = suffixesReader.ReadVLong();
                    termOrd += suffixesReader.ReadVLong();
                    lastSubFP = fp - subCode;
                }

                int targetLimit = target.offset + (target.length < termLen ? target.length : termLen);
                int targetPos = target.offset + prefix;
                // the target
                int bytePos = startBytePos;
                while (true)
                {
                    int cmp;
                    bool stop;
                    if (targetPos < targetLimit)
                    {
                        cmp = (suffixBytes[bytePos++] & 0xFF) - (target.bytes[targetPos++] & 0xFF);
                        stop = false;
                    }
                    else
                    {
                        if (!(targetPos == targetLimit))
                            throw new InvalidOperationException();
                        cmp = termLen - target.length;
                        stop = true;
                    }

                    if (cmp < 0)
                    {
                        if (nextEnt == entCount)
                        {
                            if (exactOnly)
                            {
                                FillTerm();
                            }

                            // We are done scanning this block
                            break;
                        }
                        else
                        {
                            continue;
                        }
                    }
                    else if (cmp > 0)
                    {
                        // return NOT_FOUND:
                        FillTerm();
                        if (!exactOnly && !ste.termExists)
                        {
                            // sub-frame(s):
                            ste.currentFrame = ste.PushFrame(null, ste.currentFrame.lastSubFP, termLen, prevTermOrd);
                            ste.currentFrame.LoadBlock();
                            while (ste.currentFrame.Next())
                            {
                                ste.currentFrame = ste.PushFrame(null, ste.currentFrame.lastSubFP, ste.term.Length(), prevTermOrd);
                                ste.currentFrame.LoadBlock();
                            }
                        }

                        // if (DEBUG) System.out.println("        not found");
                        return SeekStatus.NOT_FOUND;
                    }
                    else if (stop)
                    {
                        if (!(ste.termExists))
                            throw new InvalidOperationException();
                        FillTerm();
                        // if (DEBUG) System.out.println("        found!");
                        return SeekStatus.FOUND;
                    }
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
        int termLength = prefix + suffix;
        ste.term.SetLength(prefix + suffix);
        ste.term.Grow(termLength);
        Array.Copy(suffixBytes, startBytePos, ste.term.Bytes(), prefix, suffix);
    }
}