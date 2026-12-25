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
        public PostingsEnum Postings;
        public MappingPostingsSub(MergeState.DocMap docMap) : base(docMap)
        {
        }

        public override int NextDoc()
        {
            try
            {
                return Postings.NextDoc();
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
        allSubs = new MappingPostingsSub[mergeState.FieldsProducers.Length];
        for (int i = 0; i < allSubs.Length; i++)
        {
            allSubs[i] = new MappingPostingsSub(mergeState.DocMaps[i]);
        }

        this.docIDMerger = DocIDMerger<MappingPostingsSub>.Of(subs, allSubs.Length, mergeState.NeedsIndexSort);
    }

    internal MappingMultiPostingsEnum Reset(MultiPostingsEnum postingsEnum)
    {
        this.multiDocsAndPositionsEnum = postingsEnum;
        MultiPostingsEnum.EnumWithSlice[] subsArray = postingsEnum.Subs;
        int count = postingsEnum.NumSubs;
        subs.Clear();
        for (int i = 0; i < count; i++)
        {
            MappingPostingsSub sub = allSubs[subsArray[i].Slice.ReaderIndex];
            sub.Postings = subsArray[i].PostingsEnum;
            subs.Add(sub);
        }

        docIDMerger.Reset();
        return this;
    }

    public override int Freq => current.Postings.Freq;

    public override int DocID
    {
        get
        {
            if (current == null)
            {
                return -1;
            }
            else
            {
                return current.MappedDocID;
            }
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
            return NoMoreDocs;
        }
        else
        {
            return current.MappedDocID;
        }
    }

    public override int NextPosition()
    {
        int pos = current.Postings.NextPosition();
        if (pos < 0)
        {
            throw new CorruptIndexException("position=" + pos + " is negative, field=\"" + field + " doc=" + current.MappedDocID, current.Postings.ToString());
        }
        else if (pos > IndexWriter.MaxPosition)
        {
            throw new CorruptIndexException("position=" + pos + " is too large (> IndexWriter.MAX_POSITION=" + IndexWriter.MaxPosition + "), field=\"" + field + "\" doc=" + current.MappedDocID, current.Postings.ToString());
        }

        return pos;
    }

    public override int StartOffset => current.Postings.StartOffset;

    public override int EndOffset => current.Postings.EndOffset;

    public override BytesRef GetPayload()
    {
        return current.Postings.GetPayload();
    }

    public override long Cost
    {
        get
        {
            long cost = 0;
            foreach (MappingPostingsSub sub in subs)
            {
                cost += sub.Postings.Cost;
            }

            return cost;
        }
    }
}
