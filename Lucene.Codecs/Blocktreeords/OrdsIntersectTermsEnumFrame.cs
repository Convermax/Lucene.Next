using Lucene.Codecs;
using static Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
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

namespace Lucene.Codecs.Blocktreeords;
internal sealed class OrdsIntersectTermsEnumFrame
{
    internal readonly int ord;
    internal long fp;
    internal long fpOrig;
    internal long fpEnd;
    internal long lastSubFP;
    // State in automaton
    internal int state;
    internal int metaDataUpto;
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
    // Which term we will next read
    internal int nextEnt;
    // Starting termOrd for this frame, used to reset termOrd in rewind()
    internal long termOrdOrig;
    // 1 + ordinal of the current term
    internal long termOrd;
    // True if this block is either not a floor block,
    // or, it's the last sub-block of a floor block
    internal bool isLastInFloor;
    // True if all entries are terms
    internal bool isLeafBlock;
    internal int numFollowFloorBlocks;
    internal int nextFloorLabel;
    internal Transition transition = new Transition();
    internal int curTransitionMax;
    internal int transitionIndex;
    internal int transitionCount;
    internal FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
    internal readonly BlockTermState termState;
    // metadata
    public byte[] bytes;
    internal ByteArrayDataInput bytesReader;
    // Cumulative output so far
    internal Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output outputPrefix;
    internal int startBytePos;
    internal int suffix;
    private readonly OrdsIntersectTermsEnum ite;
    public OrdsIntersectTermsEnumFrame(OrdsIntersectTermsEnum ite, int ord)
    {
        this.ite = ite;
        this.ord = ord;
        this.termState = ite.fr.parent.postingsReader.NewTermState();
        this.termState.totalTermFreq = -1;
    }

    internal void LoadNextFloorBlock()
    {
        if (Asserts.Enabled && !(numFollowFloorBlocks > 0))
            throw new InvalidOperationException("numFollowFloorBlocks>0");
        do
        {
            fp = fpOrig + (floorDataReader.ReadVLong() >>> 1);
            numFollowFloorBlocks--;
            // if (DEBUG) System.out.println("    skip floor block2!  nextFloorLabel=" + (char)
            // nextFloorLabel + " vs target=" + (char) transitions[transitionIndex].getMin() + " newFP=" +
            // fp + " numFollowFloorBlocks=" + numFollowFloorBlocks);
            if (numFollowFloorBlocks != 0)
            {
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                termOrd += floorDataReader.ReadVLong();
            }
            else
            {
                nextFloorLabel = 256;
            } // if (DEBUG) System.out.println("    nextFloorLabel=" + (char) nextFloorLabel);
        }
        while (numFollowFloorBlocks != 0 && nextFloorLabel <= transition.min);
        Load(null);
    }

    public void SetState(int state)
    {
        this.state = state;
        transitionIndex = 0;
        transitionCount = ite.transitionAccessor.GetNumTransitions(state);
        if (transitionCount != 0)
        {
            ite.transitionAccessor.InitTransition(state, transition);
            ite.transitionAccessor.GetNextTransition(transition);
            curTransitionMax = transition.max;
        }
        else
        {
            curTransitionMax = -1;
        }
    }

    internal void Load(Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output)
    {
        if (output != null && output.bytes != null && transitionCount != 0)
        {
            BytesRef frameIndexData = output.bytes;
            // Floor frame
            if (floorData.Length < frameIndexData.length)
            {
                this.floorData = new byte[ArrayUtil.Oversize(frameIndexData.length, 1)];
            }

            Array.Copy(frameIndexData.bytes, frameIndexData.offset, floorData, 0, frameIndexData.length);
            floorDataReader.Reset(floorData, 0, frameIndexData.length);
            long vcode = floorDataReader.ReadVLong();
            if ((vcode & OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR) != 0)
            {
                numFollowFloorBlocks = floorDataReader.ReadVInt();
                nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                termOrd = termOrdOrig + floorDataReader.ReadVLong();
                // if (DEBUG) System.out.println("    numFollowFloorBlocks=" + numFollowFloorBlocks + "
                // nextFloorLabel=" + nextFloorLabel);
                // If current state is accept, we must process
                // first block in case it has empty suffix:
                if (!ite.byteRunnable.IsAccept(state))
                {
                    // Maybe skip floor blocks:
                    if (Asserts.Enabled && !(transitionIndex == 0))
                        throw new InvalidOperationException("transitionIndex=" + transitionIndex);
                    while (numFollowFloorBlocks != 0 && nextFloorLabel <= transition.min)
                    {
                        fp = fpOrig + (floorDataReader.ReadVLong() >>> 1);
                        numFollowFloorBlocks--;
                        // if (DEBUG) System.out.println("    skip floor block!  nextFloorLabel=" + (char)
                        // nextFloorLabel + " vs target=" + (char) transitions[0].getMin() + " newFP=" + fp + "
                        // numFollowFloorBlocks=" + numFollowFloorBlocks);
                        if (numFollowFloorBlocks != 0)
                        {
                            nextFloorLabel = floorDataReader.ReadByte() & 0xff;
                            termOrd += floorDataReader.ReadVLong();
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
        if (Asserts.Enabled && !(entCount > 0))
            throw new InvalidOperationException("entCount>0");
        isLastInFloor = (code & 1) != 0;
        // term suffixes:
        code = ite.@in.ReadVInt();
        isLeafBlock = (code & 1) != 0;
        int numBytes = code >>> 1;
        // if (DEBUG) System.out.println("      entCount=" + entCount + " lastInFloor?=" + isLastInFloor
        // + " leafBlock?=" + isLeafBlock + " numSuffixBytes=" + numBytes);
        if (suffixBytes.Length < numBytes)
        {
            suffixBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ite.@in.ReadBytes(suffixBytes, 0, numBytes);
        suffixesReader.Reset(suffixBytes, 0, numBytes);
        // stats
        numBytes = ite.@in.ReadVInt();
        if (statBytes.Length < numBytes)
        {
            statBytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
        }

        ite.@in.ReadBytes(statBytes, 0, numBytes);
        statsReader.Reset(statBytes, 0, numBytes);
        metaDataUpto = 0;
        termState.termBlockOrd = 0;
        nextEnt = 0;
        // metadata
        numBytes = ite.@in.ReadVInt();
        if (bytes == null)
        {
            bytes = new byte[ArrayUtil.Oversize(numBytes, 1)];
            bytesReader = new ByteArrayDataInput();
        }
        else if (bytes.Length < numBytes)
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

    public bool Next()
    {
        return isLeafBlock ? NextLeaf() : NextNonLeaf();
    }

    // Decodes next entry; returns true if it's a sub-block
    public bool NextLeaf()
    {
        // if (DEBUG) System.out.println("  frame.next ord=" + ord + " nextEnt=" + nextEnt + "
        // entCount=" + entCount);
        if (Asserts.Enabled && !(nextEnt != -1 && nextEnt < entCount))
            throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        suffix = suffixesReader.ReadVInt();
        startBytePos = suffixesReader.GetPosition();
        suffixesReader.SkipBytes(suffix);
        return false;
    }

    public bool NextNonLeaf()
    {
        // if (DEBUG) System.out.println("  frame.next ord=" + ord + " nextEnt=" + nextEnt + "
        // entCount=" + entCount);
        if (Asserts.Enabled && !(nextEnt != -1 && nextEnt < entCount))
            throw new InvalidOperationException("nextEnt=" + nextEnt + " entCount=" + entCount + " fp=" + fp);
        nextEnt++;
        int code = suffixesReader.ReadVInt();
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
            lastSubFP = fp - suffixesReader.ReadVLong();
            // Skip term ord
            suffixesReader.ReadVLong();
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
            // stats
            termState.docFreq = statsReader.ReadVInt();
            // if (DEBUG) System.out.println("    dF=" + state.docFreq);
            if (ite.fr.fieldInfo.GetIndexOptions() == IndexOptions.DOCS)
            {
                // all tf values are 1
                termState.totalTermFreq = termState.docFreq;
            }
            else
            {
                termState.totalTermFreq = termState.docFreq + statsReader.ReadVLong(); // if (DEBUG) System.out.println("    totTF=" + state.totalTermFreq);
            }

            // metadata
            ite.fr.parent.postingsReader.DecodeTerm(bytesReader, ite.fr.fieldInfo, termState, absolute);
            metaDataUpto++;
            absolute = false;
        }

        termState.termBlockOrd = metaDataUpto;
    }
}