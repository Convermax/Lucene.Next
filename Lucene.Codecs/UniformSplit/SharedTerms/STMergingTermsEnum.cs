using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// Combines <see cref="PostingsEnum"/> for the same term for a given field from multiple segments. It is
/// used during segment merging.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class STMergingTermsEnum : BaseTermsEnum
{
    protected readonly string fieldName;
    protected readonly MultiSegmentsPostingsEnum multiPostingsEnum;
    protected BytesRef term;
    /// <summary>
    /// Constructs a <see cref="STMergingTermsEnum"/> for a given field.
    /// </summary>
    internal STMergingTermsEnum(string fieldName, int numSegments)
    {
        this.fieldName = fieldName;
        multiPostingsEnum = new MultiSegmentsPostingsEnum(this, numSegments);
    }

    /// <summary>
    /// Resets this <see cref="STMergingTermsEnum"/> with a new term and its list of <see cref="Lucene.Codecs.UniformSplit.SharedTerms.STUniformSplitTermsWriter.SegmentPostings"/> to combine.
    /// </summary>
    /// <param name="segmentPostings">List sorted by segment index.</param>
    internal virtual void Reset(BytesRef term, IList<STUniformSplitTermsWriter.SegmentPostings> segmentPostings)
    {
        this.term = term;
        multiPostingsEnum.Reset(segmentPostings);
    }

    public override AttributeSource Attributes
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        throw new NotSupportedException();
    }

    public override BytesRef Term => term;

    public override long Ord
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override int DocFreq
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override long TotalTermFreq
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
    {
        multiPostingsEnum.SetPostingFlags(flags);
        return multiPostingsEnum;
    }

    public override ImpactsEnum GetImpacts(int flags)
    {
        throw new NotSupportedException();
    }

    public override TermState GetTermState()
    {
        throw new NotSupportedException();
    }

    public override BytesRef Next()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// <para>
    /// Combines multiple segments <see cref="PostingsEnum"/> as a single <see cref="PostingsEnum"/>, for one field
    /// and one term.
    /// </para>
    /// <para>
    /// This <see cref="PostingsEnum"/> does not extend <c>lucene.index.FilterLeafReader.FilterPostingsEnum</c> because it updates the delegate
    /// for each segment.
    /// </para>
    /// </summary>
    protected class MultiSegmentsPostingsEnum : PostingsEnum
    {
        protected readonly PostingsEnum[] reusablePostingsEnums;
        protected IList<STUniformSplitTermsWriter.SegmentPostings> segmentPostingsList;
        protected int segmentIndex;
        protected PostingsEnum postingsEnum;
        protected bool postingsEnumExhausted;
        protected MergeState.DocMap docMap;
        protected int docId;
        protected int postingsFlags;
        internal MultiSegmentsPostingsEnum(STMergingTermsEnum pclass, int numSegments)
        {
            this.pclass = pclass;
            reusablePostingsEnums = new PostingsEnum[numSegments];
        }

        /// <summary>
        /// Resets/reuse this <see cref="PostingsEnum"/>.
        /// </summary>
        /// <param name="segmentPostingsList">List of segment postings ordered by segment index.</param>
        internal virtual void Reset(IList<STUniformSplitTermsWriter.SegmentPostings> segmentPostingsList)
        {
            if (Asserts.Enabled && !(segmentPostingsList is List<STUniformSplitTermsWriter.SegmentPostings>))
                throw new InvalidOperationException("We optimize by accessing the list elements instead of creating an Iterator");
            this.segmentPostingsList = segmentPostingsList;
            segmentIndex = -1;
            postingsEnumExhausted = true;
            docId = -1;
        }

        internal virtual void SetPostingFlags(int flags)
        {
            this.postingsFlags = flags;
        }

        public override int Freq => postingsEnum.Freq;

        public override int NextPosition()
        {
            return postingsEnum.NextPosition();
        }

        public override int StartOffset => postingsEnum.StartOffset;

        public override int EndOffset => postingsEnum.EndOffset;

        public override BytesRef GetPayload()
        {
            return postingsEnum.GetPayload();
        }

        public override int DocID => docId;

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(segmentPostingsList != null))
                throw new InvalidOperationException("reset not called");
            while (true)
            {
                if (postingsEnumExhausted)
                {
                    if (segmentIndex == segmentPostingsList.Count - 1)
                    {
                        return this.docId = NoMoreDocs;
                    }
                    else
                    {
                        segmentIndex++;
                        STUniformSplitTermsWriter.SegmentPostings segmentPostings = segmentPostingsList[segmentIndex];
                        postingsEnum = GetPostings(segmentPostings);
                        postingsEnumExhausted = false;
                        docMap = segmentPostings.docMap;
                    }
                }

                int docId = postingsEnum.NextDoc();
                if (docId == NoMoreDocs)
                {
                    postingsEnumExhausted = true;
                }
                else
                {
                    docId = docMap(docId);
                    if (docId != -1)
                    {
                        if (Asserts.Enabled && !(docId > this.docId))
                            throw new InvalidOperationException("next docId=" + docId + ", current docId=" + this.docId);
                        return this.docId = docId;
                    }
                }
            }
        }

        protected virtual PostingsEnum GetPostings(STUniformSplitTermsWriter.SegmentPostings segmentPostings)
        {
            // The field is present in the segment because it is one of the segments provided in the
            // reset() method.
            return reusablePostingsEnums[segmentPostings.segmentIndex] = segmentPostings.GetPostings(this.pclass.fieldName, reusablePostingsEnums[segmentPostings.segmentIndex], postingsFlags);
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost
        {
            get
            {
                // Cost is not useful here.
                return 0;
            }
        }

        private readonly STMergingTermsEnum pclass;
    }
}
