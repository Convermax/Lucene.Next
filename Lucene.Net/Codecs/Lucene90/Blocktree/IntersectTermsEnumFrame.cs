using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
internal sealed class IntersectTermsEnumFrame
{
    internal readonly int ord;
    internal long fp;
    internal long fpOrig;
    internal long fpEnd;
    internal long lastSubFP;
    // private static boolean DEBUG = IntersectTermsEnum.DEBUG;
    // State in automaton
    internal int state;
    // State just before the last label
    internal int lastState;
    internal int metaDataUpto;
    internal byte[] suffixBytes = new byte[128];
    internal readonly ByteArrayDataInput suffixesReader = new ByteArrayDataInput();
    internal byte[] suffixLengthBytes;
    internal readonly ByteArrayDataInput suffixLengthsReader;
    internal byte[] statBytes = new byte[64];
    internal int statsSingletonRunLength = 0;
    internal readonly ByteArrayDataInput statsReader = new ByteArrayDataInput();
    internal readonly ByteArrayDataInput floorDataReader = new ByteArrayDataInput();
    // Length of prefix shared by all terms in this block
    internal int prefix;
    // Number of entries (term or sub-block) in this block
    internal int entCount;
    // Which term we will next read
    internal int nextEnt;
    // True if this block is either not a floor block,
    // or, it's the last sub-block of a floor block
    internal bool isLastInFloor;
    // True if all entries are terms
    internal bool isLeafBlock;
    internal int numFollowFloorBlocks;
    internal int nextFloorLabel;
    internal readonly Transition transition = new Transition();
    internal int transitionIndex;
    internal int transitionCount;
    internal FST.Arc<BytesRef> arc;
    internal readonly BlockTermState termState;
    // metadata buffer
    internal byte[] bytes = new byte[32];
    internal readonly ByteArrayDataInput bytesReader = new ByteArrayDataInput();
    internal int outputNum;
    internal int startBytePos;
    internal int suffix;
    private readonly IntersectTermsEnum ite;
    public IntersectTermsEnumFrame(IntersectTermsEnum ite, int ord)
    {
        this.ite = ite;
        this.ord = ord;
        this.termState = ite.fr.parent.postingsReader.NewTermState();
        this.termState.totalTermFreq = -1;
        suffixLengthBytes = new byte[32];
        suffixLengthsReader = new ByteArrayDataInput();
    }

    internal void LoadNextFloorBlock()
    {
        if (!(numFollowFloorBlocks > 0))
            Debug.Fail("nextFloorLabel=" + nextFloorLabel);
        do
        {
            fp = fpOrig + (floorDataReader.ReadVLong() >>> 1);
            numFollowFloorBlocks--;
            if (numFollowFloorBlocks != 0)
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
            }
            else
            {
                nextFloorLabel = 256;
            }
        }
        while (numFollowFloorBlocks != 0 && nextFloorLabel <= transition.min);
        Load((long)(null));
    }

    public void SetState(int state)
    {
        this.state = state;
        transitionIndex = 0;
        transitionCount = ite.automaton.GetNumTransitions(state);
        if (transitionCount != 0)
        {
            ite.automaton.InitTransition(state, transition);
            ite.automaton.GetNextTransition(transition);
        }
        else
        {
            // Must set min to -1 so the "label < min" check never falsely triggers:
            transition.min = -1;
            // Must set max to -1 so we immediately realize we need to step to the next transition and
            // then pop this frame:
            transition.max = -1;
        }
    }

    internal void Load(BytesRef frameIndexData)
    {
        floorDataReader.Reset(frameIndexData.bytes, frameIndexData.offset, frameIndexData.length);
        Load(ite.fr.ReadVLongOutput(floorDataReader));
    }

    internal void Load(SegmentTermsEnum.OutputAccumulator outputAccumulator)
    {
        outputAccumulator.PrepareRead();
        long code = ite.fr.ReadVLongOutput(outputAccumulator);
        outputAccumulator.SetFloorData(floorDataReader);
        Load(code);
    }

    internal void Load(long blockCode)
    {
        if (blockCode != null)
        {
            // This block is the first one in a possible sequence of floor blocks corresponding to a
            // single seek point from the FST terms index
            if ((blockCode & Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR) != 0)
            {
                // Floor frame
                numFollowFloorBlocks = floorDataReader.ReadVInt();
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                // If current state is not accept, and has transitions, we must process
                // first block in case it has empty suffix:
                if (ite.runAutomaton.IsAccept(state) == false && transitionCount != 0)
                {
                    // Maybe skip floor blocks:
                    if (!(transitionIndex == 0))
                        Debug.Fail("transitionIndex=" + transitionIndex);
                    while (numFollowFloorBlocks != 0 && nextFloorLabel <= transition.min)
                    {
                        fp = fpOrig + (floorDataReader.ReadVLong() >>> 1);
                        numFollowFloorBlocks--;
                        if (numFollowFloorBlocks != 0)
                        {
                            nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                        }
                        else
                        {
                            nextFloorLabel = 256;
                        }
                    }
                }
            }
        }

        ite.@in.Seek(fp);
        int code = ite.@in.ReadVInt();
        entCount = code >>> 1;
        if (!(entCount > 0))
            Debug.Fail("entCount>0");
        isLastInFloor = (code & 1) != 0;
        // term suffixes:
        long codeL = ite.@in.ReadVLong();
        isLeafBlock = (codeL & 0x04) != 0;
        int numSuffixBytes = (int)((codeL >>> 3));
        if (suffixBytes.Length < numSuffixBytes)
        {
            suffixBytes = new byte[ArrayUtil.Oversize(numSuffixBytes, 1)];
        }

        CompressionAlgorithm compressionAlg;
        try
        {
            compressionAlg = CompressionAlgorithm.ByCode((int)(codeL) & 0x03);
        }
        catch (ArgumentException e)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException(e.GetMessage(), ite.@in, e);
        }

        compressionAlg.Read(ite.@in, suffixBytes, numSuffixBytes);
        suffixesReader.Reset(suffixBytes, 0, numSuffixBytes);
        int numSuffixLengthBytes = ite.@in.ReadVInt();
        bool allEqual = (numSuffixLengthBytes & 0x01) != 0;
        numSuffixLengthBytes >>>= 1;
        if (suffixLengthBytes.Length < numSuffixLengthBytes)
        {
            suffixLengthBytes = new byte[ArrayUtil.Oversize(numSuffixLengthBytes, 1)];
        }

        if (allEqual)
        {
            DummyArrays.Fill(suffixLengthBytes, 0, numSuffixLengthBytes, ite.@in.ReadByte());
        }
        else
        {
            ite.@in.ReadBytes(suffixLengthBytes, 0, numSuffixLengthBytes);
        }

        suffixLengthsReader.Reset(suffixLengthBytes, 0, numSuffixLengthBytes);
        // stats
        int numBytes = ite.@in.ReadVInt();
        if (statBytes.Length < numBytes)
        {
            statBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ite.@in.ReadBytes(statBytes, 0, numBytes);
        statsReader.Reset(statBytes, 0, numBytes);
        statsSingletonRunLength = 0;
        metaDataUpto = 0;
        termState.termBlockOrd = 0;
        nextEnt = 0;
        // metadata
        numBytes = ite.@in.ReadVInt();
        if (bytes.Length < numBytes)
        {
            bytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ite.@in.ReadBytes(bytes, 0, numBytes);
        bytesReader.Reset(bytes, 0, numBytes);
        if (!isLastInFloor)
        {
            // Sub-blocks of a single floor block are always
            // written one after another -- tail recurse:
            fpEnd = ite.@in.GetFilePointer();
        }
    }

    // TODO: maybe add scanToLabel; should give perf boost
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
        if (!(nextEnt != -1 && nextEnt < entCount))
            Debug.Fail("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        suffix = suffixLengthsReader.ReadVInt();
        startBytePos = suffixesReader.GetPosition();
        suffixesReader.SkipBytes(suffix);
    }

    public bool NextNonLeaf()
    {
        if (!(nextEnt != -1 && nextEnt < entCount))
            Debug.Fail("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        int code = suffixLengthsReader.ReadVInt();
        suffix = code >>> 1;
        startBytePos = suffixesReader.GetPosition();
        suffixesReader.SkipBytes(suffix);
        if ((code & 1) == 0)
        {
            // A normal term
            termState.termBlockOrd++;
            return false;
        }
        else
        {
            // A sub-block; make sub-FP absolute:
            lastSubFP = fp - suffixLengthsReader.ReadVLong();
            return true;
        }
    }

    public int GetTermBlockOrd()
    {
        return isLeafBlock ? nextEnt : termState.termBlockOrd;
    }

    public void DecodeMetaData()
    {
        // lazily catch up on metadata decode:
        int limit = GetTermBlockOrd();
        bool absolute = metaDataUpto == 0;
        if (!(limit > 0))
            Debug.Fail("limit>0");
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
            // stats
            if (statsSingletonRunLength > 0)
            {
                termState.docFreq = 1;
                termState.totalTermFreq = 1;
                statsSingletonRunLength--;
            }
            else
            {
                int token = statsReader.ReadVInt();
                if ((token & 1) == 1)
                {
                    termState.docFreq = 1;
                    termState.totalTermFreq = 1;
                    statsSingletonRunLength = token >>> 1;
                }
                else
                {
                    termState.docFreq = token >>> 1;
                    if (ite.fr.fieldInfo.GetIndexOptions() == IndexOptions.DOCS)
                    {
                        termState.totalTermFreq = termState.docFreq;
                    }
                    else
                    {
                        termState.totalTermFreq = termState.docFreq + statsReader.ReadVLong();
                    }
                }
            }

            // metadata
            ite.fr.parent.postingsReader.DecodeTerm(bytesReader, ite.fr.fieldInfo, termState, absolute);
            metaDataUpto++;
            absolute = false;
        }

        termState.termBlockOrd = metaDataUpto;
    }
}