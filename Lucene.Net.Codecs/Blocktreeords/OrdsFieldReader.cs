using Org.Apache.Lucene.Util.Fst.FST;
using static Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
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

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
internal sealed class OrdsFieldReader : Terms
{
    internal readonly long numTerms;
    internal readonly FieldInfo fieldInfo;
    internal readonly long sumTotalTermFreq;
    internal readonly long sumDocFreq;
    internal readonly int docCount;
    internal readonly long indexStartFP;
    internal readonly long rootBlockFP;
    internal readonly Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output rootCode;
    internal readonly BytesRef minTerm;
    internal readonly BytesRef maxTerm;
    internal readonly OrdsBlockTreeTermsReader parent;
    internal readonly FST<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> index;
    internal OrdsFieldReader(OrdsBlockTreeTermsReader parent, FieldInfo fieldInfo, long numTerms, Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output rootCode, long sumTotalTermFreq, long sumDocFreq, int docCount, long indexStartFP, IndexInput indexIn, BytesRef minTerm, BytesRef maxTerm)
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
        this.indexStartFP = indexStartFP;
        this.rootCode = rootCode;
        this.minTerm = minTerm;
        this.maxTerm = maxTerm;
        rootBlockFP = (new ByteArrayDataInput(rootCode.Bytes().bytes, rootCode.Bytes().offset, rootCode.Bytes().length)).ReadVLong() >>> OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS;
        if (indexIn != null)
        {
            IndexInput clone = indexIn.Clone();
            // System.out.println("start=" + indexStartFP + " field=" + fieldInfo.name);
            clone.Seek(indexStartFP);
            index = new FST(ReadMetadata(clone, OrdsBlockTreeTermsWriter.FST_OUTPUTS), clone); /*
      if (true) {
        final String dotFileName = "/tmp/" + parent.segment + "_" + fieldInfo.name + ".dot";
        Writer w = new OutputStreamWriter(new FileOutputStream(dotFileName));
        Util.toDot(index, w, false, false);
        System.out.println("FST INDEX: SAVED to " + dotFileName);
        w.close();
      }
      */
        }
        else
        {
            index = null;
        }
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
        return new OrdsSegmentTermsEnum(this);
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
        if (compiled.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }

        return new OrdsIntersectTermsEnum(this, compiled, startTerm);
    }

    public override string ToString()
    {
        return "OrdsBlockTreeTerms(terms=" + numTerms + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
    }
}