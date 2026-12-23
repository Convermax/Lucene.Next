using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Codecs.Uniformsplit.Sharedterms;
internal class STMergingTermsEnum : BaseTermsEnum
{
    protected readonly string fieldName;
    protected readonly MultiSegmentsPostingsEnum multiPostingsEnum;
    protected BytesRef term;
    /// <summary>
    /// Constructs a {@link STMergingTermsEnum} for a given field.
    /// </summary>
    internal STMergingTermsEnum(string fieldName, int numSegments)
    {
        this.fieldName = fieldName;
        multiPostingsEnum = new MultiSegmentsPostingsEnum(this, numSegments);
    }

    /// <summary>
    /// Resets this {@link STMergingTermsEnum} with a new term and its list of {@link
    /// STUniformSplitTermsWriter.SegmentPostings} to combine.
    /// </summary>
    /// <param name = "segmentPostings">List sorted by segment index.</param>
    internal virtual void Reset(BytesRef term, IList<STUniformSplitTermsWriter.SegmentPostings> segmentPostings)
    {
        this.term = term;
        multiPostingsEnum.Reset(segmentPostings);
    }

    public override AttributeSource Attributes()
    {
        throw new NotSupportedException();
    }

    public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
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

    public override BytesRef Term()
    {
        return term;
    }

    public override long Ord()
    {
        throw new NotSupportedException();
    }

    public override int DocFreq()
    {
        throw new NotSupportedException();
    }

    public override long TotalTermFreq()
    {
        throw new NotSupportedException();
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        multiPostingsEnum.SetPostingFlags(flags);
        return multiPostingsEnum;
    }

    public override ImpactsEnum Impacts(int flags)
    {
        throw new NotSupportedException();
    }

    public override TermState TermState()
    {
        throw new NotSupportedException();
    }

    public override BytesRef Next()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Combines multiple segments {@link PostingsEnum} as a single {@link PostingsEnum}, for one field
    /// and one term.
    /// 
    /// <p>This {@link PostingsEnum} does not extend {@link
    /// lucene.index.FilterLeafReader.FilterPostingsEnum} because it updates the delegate
    /// for each segment.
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
        /// Resets/reuse this {@link PostingsEnum}.
        /// </summary>
        /// <param name = "segmentPostingsList">List of segment postings ordered by segment index.</param>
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

        public override int Freq()
        {
            return postingsEnum.Freq();
        }

        public override int NextPosition()
        {
            return postingsEnum.NextPosition();
        }

        public override int StartOffset()
        {
            return postingsEnum.StartOffset();
        }

        public override int EndOffset()
        {
            return postingsEnum.EndOffset();
        }

        public override BytesRef GetPayload()
        {
            return postingsEnum.GetPayload();
        }

        public override int DocID()
        {
            return docId;
        }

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
                        return this.docId = NO_MORE_DOCS;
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
                if (docId == NO_MORE_DOCS)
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

        public override long Cost()
        {
            // Cost is not useful here.
            return 0;
        }

        private readonly STMergingTermsEnum pclass;
    }
}