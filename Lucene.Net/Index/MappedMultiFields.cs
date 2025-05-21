using static Org.Apache.Lucene.Index.FilterLeafReader;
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

namespace Org.Apache.Lucene.Index;
public class MappedMultiFields : Org.Apache.Lucene.Index.FilterLeafReader.FilterFields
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

    public override Terms Terms(string field)
    {
        MultiTerms terms = (MultiTerms)(@in.Terms(field));
        if (terms == null)
        {
            return null;
        }
        else
        {
            return new MappedMultiTerms(field, mergeState, terms);
        }
    }

    private class MappedMultiTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
    {
        internal readonly MergeState mergeState;
        internal readonly string field;
        public MappedMultiTerms(string field, MergeState mergeState, MultiTerms multiTerms) : base(multiTerms)
        {
            this.field = field;
            this.mergeState = mergeState;
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            Org.Apache.Lucene.Index.TermsEnum iterator = @in.GetEnumerator();
            if (iterator == TermsEnum.EMPTY)
            {
                // LUCENE-6826
                return TermsEnum.EMPTY;
            }
            else
            {
                return new MappedMultiTermsEnum(field, mergeState, (MultiTermsEnum)(iterator));
            }
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override long GetSumTotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override long GetSumDocFreq()
        {
            throw new NotSupportedException();
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }
    }

    private class MappedMultiTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
    {
        internal readonly MergeState mergeState;
        internal readonly string field;
        public MappedMultiTermsEnum(string field, MergeState mergeState, MultiTermsEnum multiTermsEnum) : base(multiTermsEnum)
        {
            this.field = field;
            this.mergeState = mergeState;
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
            MappingMultiPostingsEnum mappingDocsAndPositionsEnum;
            if (reuse is MappingMultiPostingsEnum)
            {
                MappingMultiPostingsEnum postings = (MappingMultiPostingsEnum)(reuse);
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

            MultiPostingsEnum docsAndPositionsEnum = (MultiPostingsEnum)(@in.Postings(mappingDocsAndPositionsEnum.multiDocsAndPositionsEnum, flags));
            mappingDocsAndPositionsEnum.Reset(docsAndPositionsEnum);
            return mappingDocsAndPositionsEnum;
        }
    }
}