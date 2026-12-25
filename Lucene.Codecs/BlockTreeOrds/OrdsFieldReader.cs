using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
using static Lucene.Codecs.BlockTreeOrds.FSTOrdsOutputs;

namespace Lucene.Codecs.BlockTreeOrds;

/// <summary>
/// BlockTree's implementation of <see cref="Terms"/>.
/// </summary>
internal sealed class OrdsFieldReader : Terms
{
    internal readonly long numTerms;
    internal readonly FieldInfo fieldInfo;
    internal readonly long sumTotalTermFreq;
    internal readonly long sumDocFreq;
    internal readonly int docCount;
    internal readonly long indexStartFP;
    internal readonly long rootBlockFP;
    internal readonly FSTOrdsOutputs.Output rootCode;
    internal readonly BytesRef minTerm;
    internal readonly BytesRef maxTerm;
    internal readonly OrdsBlockTreeTermsReader parent;
    internal readonly FST<FSTOrdsOutputs.Output> index;
    internal OrdsFieldReader(OrdsBlockTreeTermsReader parent, FieldInfo fieldInfo, long numTerms, FSTOrdsOutputs.Output rootCode, long sumTotalTermFreq, long sumDocFreq, int docCount, long indexStartFP, IndexInput indexIn, BytesRef minTerm, BytesRef maxTerm)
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
        this.indexStartFP = indexStartFP;
        this.rootCode = rootCode;
        this.minTerm = minTerm;
        this.maxTerm = maxTerm;
        rootBlockFP = new ByteArrayDataInput(rootCode.Bytes.Bytes, rootCode.Bytes.Offset, rootCode.Bytes.Length).ReadVLong() >>> OrdsBlockTreeTermsWriter.OutputFlagsNumBits;
        if (indexIn != null)
        {
            IndexInput clone = indexIn.Clone();
            // System.out.println("start=" + indexStartFP + " field=" + fieldInfo.name);
            clone.Seek(indexStartFP);
            index = new FST<Output>(FST<Output>.ReadMetadata(clone, OrdsBlockTreeTermsWriter.FstOutputs), clone);
        }
        else
        {
            index = null;
        }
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

    public override bool HasFreqs => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs);

    public override bool HasOffsets => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);

    public override bool HasPositions => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);

    public override bool HasPayloads => fieldInfo.HasPayloads;

    public override TermsEnum GetIterator()
    {
        return new OrdsSegmentTermsEnum(this);
    }

    public override long Count => numTerms;

    public override long SumTotalTermFreq => sumTotalTermFreq;

    public override long SumDocFreq => sumDocFreq;

    public override int DocCount => docCount;

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        if (compiled.Type != CompiledAutomaton.AutomatonType.Normal)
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
