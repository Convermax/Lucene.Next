using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// BlockTree's implementation of <see cref="Terms"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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

    public override BytesRef Min
    {
        get
        {
            if (minTerm == null)
            {
                // Older index that didn't store min/maxTerm
                return base.Min;
            }
            else
            {
                return minTerm;
            }
        }
    }

    public override BytesRef Max
    {
        get
        {
            if (maxTerm == null)
            {
                // Older index that didn't store min/maxTerm
                return base.Max;
            }
            else
            {
                return maxTerm;
            }
        }
    }

    /// <summary>
    /// For debugging -- used by CheckIndex too
    /// </summary>
    public override Stats GetStats()
    {
        return new SegmentTermsEnum(this, NewReader()).ComputeBlockStats();
    }

    public override bool HasFreqs => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs);

    public override bool HasOffsets => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);

    public override bool HasPositions => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);

    public override bool HasPayloads => fieldInfo.HasPayloads;

    public override TermsEnum GetIterator()
    {
        return new SegmentTermsEnum(this, NewReader());
    }

    internal override TermsEnum GetIterator(BytesRef term, TermState state)
    {
        return new KnownTermsEnum(this, term, (BlockTermState)state);
    }

    /// <summary>
    /// Java makes a <see cref="SegmentTermsEnum"/> with its buffers for every word of a query, only to ask it for the postings.
    /// </summary>
    private sealed class KnownTermsEnum(FieldReader field, BytesRef term, BlockTermState state) : BaseTermsEnum
    {
        public override BytesRef Term => term;

        public override long Ord => throw new NotSupportedException();

        public override int DocFreq => state.DocFreq;

        public override long TotalTermFreq => state.TotalTermFreq;

        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            return field.parent.postingsReader.GetPostings(field.fieldInfo, state, reuse, flags);
        }

        public override ImpactsEnum GetImpacts(int flags)
        {
            return field.parent.postingsReader.GetImpacts(field.fieldInfo, state, flags);
        }

        public override BytesRef Next() => throw new NotSupportedException();

        public override SeekStatus SeekCeil(BytesRef text) => throw new NotSupportedException();

        public override void SeekExact(long ord) => throw new NotSupportedException();
    }

    public override long Count => numTerms;

    public override long SumTotalTermFreq => sumTotalTermFreq;

    public override long SumDocFreq => sumDocFreq;

    public override int DocCount => docCount;

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        return Intersect(compiled, startTerm, null);
    }

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
    {
        // if (DEBUG) System.out.println("  FieldReader.intersect startTerm=" +
        // ToStringUtils.bytesRefToString(startTerm));
        // System.out.println("intersect: " + compiled.type + " a=" + compiled.automaton);
        // TODO: we could push "it's a range" or "it's a prefix" down into IntersectTermsEnum?
        // can we optimize knowing that...?
        if (compiled.Type != CompiledAutomaton.AutomatonType.Normal)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }

        return new IntersectTermsEnum(this, NewReader(), compiled.TransitionAccessor, compiled.ByteRunnable, compiled.CommonSuffixRef, startTerm, queryTimeout);
    }

    public override string ToString()
    {
        return "BlockTreeTerms(seg=" + parent.segment + " terms=" + numTerms + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
    }
}
