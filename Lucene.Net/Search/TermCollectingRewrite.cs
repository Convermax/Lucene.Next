using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
internal abstract class TermCollectingRewrite<B> : MultiTermQuery.RewriteMethod
{
    /// <summary>
    /// Return a suitable builder for the top-level Query for holding all expanded terms.
    /// </summary>
    protected abstract B GetTopLevelBuilder();
    /// <summary>
    /// Finalize the creation of the query from the builder.
    /// </summary>
    protected abstract Query Build(B builder);
    /// <summary>
    /// Add a MultiTermQuery term to the top-level query builder.
    /// </summary>
    protected void AddClause(B topLevel, Term term, int docCount, float boost)
    {
        AddClause(topLevel, term, docCount, boost, null);
    }

    protected abstract void AddClause(B topLevel, Term term, int docCount, float boost, TermStates states);
    internal void CollectTerms(IndexReader reader, MultiTermQuery query, TermCollector collector)
    {
        IndexReaderContext topReaderContext = reader.GetContext();
        foreach (LeafReaderContext context in topReaderContext.Leaves())
        {
            Terms terms = context.Reader().Terms(query.field);
            if (terms == null)
            {
                // field does not exist
                continue;
            }

            Org.Apache.Lucene.Index.TermsEnum termsEnum = GetTermsEnum(query, terms, collector.attributes);
            if (!(termsEnum != null))
                Debug.Fail("termsEnum!=null");
            if (termsEnum == TermsEnum.EMPTY)
                continue;
            collector.SetReaderContext(topReaderContext, context);
            collector.SetNextEnum(termsEnum);
            BytesRef bytes;
            while ((bytes = termsEnum.Next()) != null)
            {
                if (!collector.Collect(bytes))
                    // interrupt whole term collection, so also don't iterate other subReaders
                    return; // interrupt whole term collection, so also don't iterate other subReaders
            }
        }
    }

    internal abstract class TermCollector
    {
        protected LeafReaderContext readerContext;
        protected IndexReaderContext topReaderContext;
        public virtual void SetReaderContext(IndexReaderContext topReaderContext, LeafReaderContext readerContext)
        {
            this.readerContext = readerContext;
            this.topReaderContext = topReaderContext;
        }

        /// <summary>
        /// attributes used for communication with the enum
        /// </summary>
        public readonly AttributeSource attributes = new AttributeSource();
        /// <summary>
        /// return false to stop collecting
        /// </summary>
        public abstract bool Collect(BytesRef bytes);
        /// <summary>
        /// the next segment's {@link TermsEnum} that is used to collect terms
        /// </summary>
        public abstract void SetNextEnum(Org.Apache.Lucene.Index.TermsEnum termsEnum);
    }
}