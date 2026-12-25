namespace Lucene.Index;

/// <summary>
/// A <see cref="Fields"/> implementation that merges multiple Fields into one, and maps around deleted
/// documents. This is used for merging.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MappedMultiFields : FilterLeafReader.FilterFields
{
    internal readonly MergeState mergeState;
    /// <summary>
    /// Create a new MappedMultiFields for merging, based on the supplied mergestate and merged view of
    /// terms.
    /// </summary>
    public MappedMultiFields(MergeState mergeState, MultiFields multiFields) : base(multiFields)
    {
        this.mergeState = mergeState;
    }

    public override Terms GetTerms(string field)
    {
        MultiTerms terms = (MultiTerms)@in.GetTerms(field);
        if (terms == null)
        {
            return null;
        }
        else
        {
            return new MappedMultiTerms(field, mergeState, terms);
        }
    }

    private class MappedMultiTerms : FilterLeafReader.FilterTerms
    {
        internal readonly MergeState mergeState;
        internal readonly string field;
        public MappedMultiTerms(string field, MergeState mergeState, MultiTerms multiTerms) : base(multiTerms)
        {
            this.field = field;
            this.mergeState = mergeState;
        }

        public override TermsEnum GetIterator()
        {
            TermsEnum iterator = @in.GetIterator();
            if (iterator == TermsEnum.Empty)
            {
                // LUCENE-6826
                return TermsEnum.Empty;
            }
            else
            {
                return new MappedMultiTermsEnum(field, mergeState, (MultiTermsEnum)iterator);
            }
        }

        public override long Count
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long SumTotalTermFreq
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long SumDocFreq
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int DocCount
        {
            get
            {
                throw new NotSupportedException();
            }
        }
    }

    private class MappedMultiTermsEnum : FilterLeafReader.FilterTermsEnum
    {
        internal readonly MergeState mergeState;
        internal readonly string field;
        public MappedMultiTermsEnum(string field, MergeState mergeState, MultiTermsEnum multiTermsEnum) : base(multiTermsEnum)
        {
            this.field = field;
            this.mergeState = mergeState;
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
            MappingMultiPostingsEnum mappingDocsAndPositionsEnum;
            if (reuse is MappingMultiPostingsEnum postings)
            {
                if (postings.field.Equals(this.field))
                {
                    mappingDocsAndPositionsEnum = postings;
                }
                else
                {
                    mappingDocsAndPositionsEnum = new MappingMultiPostingsEnum(field, mergeState);
                }
            }
            else
            {
                mappingDocsAndPositionsEnum = new MappingMultiPostingsEnum(field, mergeState);
            }

            MultiPostingsEnum docsAndPositionsEnum = (MultiPostingsEnum)@in.GetPostings(mappingDocsAndPositionsEnum.multiDocsAndPositionsEnum, flags);
            mappingDocsAndPositionsEnum.Reset(docsAndPositionsEnum);
            return mappingDocsAndPositionsEnum;
        }
    }
}
