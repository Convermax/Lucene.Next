using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Exposes flex API, merged from flex API of sub-segments, remapping docIDs (this is used for
/// segment merging).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class MappingMultiPostingsEnum : PostingsEnum
{
    internal MultiPostingsEnum multiDocsAndPositionsEnum;
    internal readonly string field;
    private readonly DocIDMerger<MappingPostingsSub> docIDMerger;
    private MappingPostingsSub current;
    private readonly MappingPostingsSub[] allSubs;
    private readonly IList<MappingPostingsSub> subs = new List<MappingPostingsSub>();
    private class MappingPostingsSub : DocIDMerger<MappingPostingsSub>.Sub
    {
        public PostingsEnum postings;
        public MappingPostingsSub(MergeState.DocMap docMap) : base(docMap)
        {
        }

        public override int NextDoc()
        {
            try
            {
                return postings.NextDoc();
            }
            catch (IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MappingMultiPostingsEnum(string field, MergeState mergeState)
    {
        this.field = field;
        allSubs = new MappingPostingsSub[mergeState.fieldsProducers.Length];
        for (int i = 0; i < allSubs.Length; i++)
        {
            allSubs[i] = new MappingPostingsSub(mergeState.docMaps[i]);
        }

        this.docIDMerger = DocIDMerger<MappingPostingsSub>.Of(subs, allSubs.Length, mergeState.needsIndexSort);
    }

    internal MappingMultiPostingsEnum Reset(MultiPostingsEnum postingsEnum)
    {
        this.multiDocsAndPositionsEnum = postingsEnum;
        MultiPostingsEnum.EnumWithSlice[] subsArray = postingsEnum.GetSubs();
        int count = postingsEnum.GetNumSubs();
        subs.Clear();
        for (int i = 0; i < count; i++)
        {
            MappingPostingsSub sub = allSubs[subsArray[i].slice.readerIndex];
            sub.postings = subsArray[i].postingsEnum;
            subs.Add(sub);
        }

        docIDMerger.Reset();
        return this;
    }

    public override int Freq()
    {
        return current.postings.Freq();
    }

    public override int DocID()
    {
        if (current == null)
        {
            return -1;
        }
        else
        {
            return current.mappedDocID;
        }
    }

    public override int Advance(int target)
    {
        throw new NotSupportedException();
    }

    public override int NextDoc()
    {
        current = docIDMerger.Next();
        if (current == null)
        {
            return NO_MORE_DOCS;
        }
        else
        {
            return current.mappedDocID;
        }
    }

    public override int NextPosition()
    {
        int pos = current.postings.NextPosition();
        if (pos < 0)
        {
            throw new CorruptIndexException("position=" + pos + " is negative, field=\"" + field + " doc=" + current.mappedDocID, current.postings.ToString());
        }
        else if (pos > IndexWriter.MAX_POSITION)
        {
            throw new CorruptIndexException("position=" + pos + " is too large (> IndexWriter.MAX_POSITION=" + IndexWriter.MAX_POSITION + "), field=\"" + field + "\" doc=" + current.mappedDocID, current.postings.ToString());
        }

        return pos;
    }

    public override int StartOffset()
    {
        return current.postings.StartOffset();
    }

    public override int EndOffset()
    {
        return current.postings.EndOffset();
    }

    public override BytesRef GetPayload()
    {
        return current.postings.GetPayload();
    }

    public override long Cost()
    {
        long cost = 0;
        foreach (MappingPostingsSub sub in subs)
        {
            cost += sub.postings.Cost();
        }

        return cost;
    }
}
