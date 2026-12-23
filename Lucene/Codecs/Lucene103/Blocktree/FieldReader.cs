using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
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
public sealed class FieldReader : Terms
{
    internal readonly long numTerms;
    internal readonly FieldInfo fieldInfo;
    internal readonly long sumTotalTermFreq;
    internal readonly long sumDocFreq;
    internal readonly int docCount;
    internal readonly BytesRef minTerm;
    internal readonly BytesRef maxTerm;
    internal readonly long indexStart;
    internal readonly long rootFP;
    internal readonly long indexEnd;
    internal readonly Lucene103BlockTreeTermsReader parent;
    internal readonly IndexInput indexIn;
    internal FieldReader(Lucene103BlockTreeTermsReader parent, FieldInfo fieldInfo, long numTerms, long sumTotalTermFreq, long sumDocFreq, int docCount, IndexInput metaIn, IndexInput indexIn, BytesRef minTerm, BytesRef maxTerm)
    {
        if (Asserts.Enabled && !(numTerms > 0))
            throw new InvalidOperationException("numTerms>0");
        this.fieldInfo = fieldInfo;
        // DEBUG = BlockTreeTermsReader.DEBUG && fieldInfo.name.equals("id");
        this.parent = parent;
        this.numTerms = numTerms;
        this.sumTotalTermFreq = sumTotalTermFreq;
        this.sumDocFreq = sumDocFreq;
        this.docCount = docCount;
        this.minTerm = minTerm;
        this.maxTerm = maxTerm;
        this.indexStart = metaIn.ReadVLong();
        this.rootFP = metaIn.ReadVLong();
        this.indexEnd = metaIn.ReadVLong();
        this.indexIn = indexIn;
    }
    private TrieReader NewReader()
    {
        return new TrieReader(indexIn.Slice("trie index", indexStart, indexEnd - indexStart), rootFP);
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
        return new SegmentTermsEnum(this, NewReader()).ComputeBlockStats();
    }

    public override bool HasFreqs()
    {
        return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
    }

    public override bool HasOffsets()
    {
        return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
    }

    public override bool HasPositions()
    {
        return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
    }

    public override bool HasPayloads()
    {
        return fieldInfo.HasPayloads();
    }

    public override Lucene.Index.TermsEnum GetEnumerator()
    {
        return new SegmentTermsEnum(this, NewReader());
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

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        return Intersect(compiled, startTerm, null);
    }

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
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

        return new IntersectTermsEnum(this, NewReader(), compiled.GetTransitionAccessor(), compiled.GetByteRunnable(), compiled.commonSuffixRef, startTerm, queryTimeout);
    }

    public override string ToString()
    {
        return "BlockTreeTerms(seg=" + parent.segment + " terms=" + numTerms + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
    }
}