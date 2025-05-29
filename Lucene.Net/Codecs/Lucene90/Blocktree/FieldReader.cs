using static Org.Apache.Lucene.Codecs.Lucene90.Blocktree.Lucene90BlockTreeTermsReader;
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
public sealed class FieldReader : Terms
{
    internal readonly long numTerms;
    internal readonly FieldInfo fieldInfo;
    internal readonly long sumTotalTermFreq;
    internal readonly long sumDocFreq;
    internal readonly int docCount;
    internal readonly long rootBlockFP;
    internal readonly BytesRef rootCode;
    internal readonly BytesRef minTerm;
    internal readonly BytesRef maxTerm;
    internal readonly Lucene90BlockTreeTermsReader parent;
    internal readonly FST<BytesRef> index;
    internal FieldReader(Lucene90BlockTreeTermsReader parent, FieldInfo fieldInfo, long numTerms, BytesRef rootCode, long sumTotalTermFreq, long sumDocFreq, int docCount, long indexStartFP, IndexInput metaIn, IndexInput indexIn, BytesRef minTerm, BytesRef maxTerm)
    {
        if (!(numTerms > 0))
            Debug.Fail("numTerms>0");
        this.fieldInfo = fieldInfo;
        // DEBUG = BlockTreeTermsReader.DEBUG && fieldInfo.name.equals("id");
        this.parent = parent;
        this.numTerms = numTerms;
        this.sumTotalTermFreq = sumTotalTermFreq;
        this.sumDocFreq = sumDocFreq;
        this.docCount = docCount;
        this.minTerm = minTerm;
        this.maxTerm = maxTerm;
        // if (DEBUG) {
        //   System.out.println("BTTR: seg=" + segment + " field=" + fieldInfo.name + " rootBlockCode="
        // + rootCode + " divisor=" + indexDivisor);
        // }
        rootBlockFP = ReadVLongOutput(new ByteArrayDataInput(rootCode.bytes, rootCode.offset, rootCode.length)) >>> Lucene90BlockTreeTermsReader.OUTPUT_FLAGS_NUM_BITS;
        // Initialize FST always off-heap.
        var metadata = FST.ReadMetadata(metaIn, ByteSequenceOutputs.GetSingleton());
        index = FST.FromFSTReader(metadata, new OffHeapFSTStore(indexIn, indexStartFP, metadata));
        /*
         if (false) {
         final String dotFileName = segment + "_" + fieldInfo.name + ".dot";
         Writer w = new OutputStreamWriter(new FileOutputStream(dotFileName));
         Util.toDot(index, w, false, false);
         System.out.println("FST INDEX: SAVED to " + dotFileName);
         w.close();
         }
         */
        BytesRef emptyOutput = metadata.GetEmptyOutput();
        if (rootCode.Equals(emptyOutput) == false)
        {
            // TODO: this branch is never taken
            if (!(false))
                Debug.Fail("false");
            this.rootCode = rootCode;
        }
        else
        {
            this.rootCode = emptyOutput;
        }
    }

    internal long ReadVLongOutput(Org.Apache.Lucene.Store.DataInput @in)
    {
        if (parent.version >= VERSION_MSB_VLONG_OUTPUT)
        {
            return ReadMSBVLong(@in);
        }
        else
        {
            return @in.ReadVLong();
        }
    }

    /// <summary>
    /// Decodes a variable length byte[] in MSB order back to long, as written by {@link
    /// Lucene90BlockTreeTermsWriter#writeMSBVLong}.
    /// 
    /// <p>Package private for testing.
    /// </summary>
    internal static long ReadMSBVLong(Org.Apache.Lucene.Store.DataInput @in)
    {
        long l = 0L;
        while (true)
        {
            byte b = @in.ReadByte();
            l = (l << 7) | (b & 0x7FL);
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return l;
    }

    public override BytesRef GetMin()
    {
        if (minTerm == null)
        {
            // Older index that didn't store min/maxTerm
            return base.GetMin();
        }
        else
        {
            return minTerm;
        }
    }

    public override BytesRef GetMax()
    {
        if (maxTerm == null)
        {
            // Older index that didn't store min/maxTerm
            return base.GetMax();
        }
        else
        {
            return maxTerm;
        }
    }

    /// <summary>
    /// For debugging -- used by CheckIndex too
    /// </summary>
    public override Stats GetStats()
    {
        return new SegmentTermsEnum(this).ComputeBlockStats();
    }

    public override bool HasFreqs()
    {
        return fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
    }

    public override bool HasOffsets()
    {
        return fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
    }

    public override bool HasPositions()
    {
        return fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
    }

    public override bool HasPayloads()
    {
        return fieldInfo.HasPayloads();
    }

    public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
    {
        return new SegmentTermsEnum(this);
    }

    public override long Size()
    {
        return numTerms;
    }

    public override long GetSumTotalTermFreq()
    {
        return sumTotalTermFreq;
    }

    public override long GetSumDocFreq()
    {
        return sumDocFreq;
    }

    public override int GetDocCount()
    {
        return docCount;
    }

    public override Org.Apache.Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        // if (DEBUG) System.out.println("  FieldReader.intersect startTerm=" +
        // ToStringUtils.bytesRefToString(startTerm));
        // System.out.println("intersect: " + compiled.type + " a=" + compiled.automaton);
        // TODO: we could push "it's a range" or "it's a prefix" down into IntersectTermsEnum?
        // can we optimize knowing that...?
        if (compiled.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }

        return new IntersectTermsEnum(this, compiled.GetTransitionAccessor(), compiled.GetByteRunnable(), compiled.commonSuffixRef, startTerm);
    }

    public override string ToString()
    {
        return "BlockTreeTerms(seg=" + parent.segment + " terms=" + numTerms + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
    }
}