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
internal sealed class MultiTermQueryConstantScoreWrapper<Q> : AbstractMultiTermQueryConstantScoreWrapper<Q>
{
    internal MultiTermQueryConstantScoreWrapper(Q query) : base(query)
    {
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousRewritingWeight(query, boost, scoreMode, searcher, this);
    }

    private sealed class AnonymousRewritingWeight : RewritingWeight
    {
        protected override WeightOrDocIdSetIterator RewriteInner(LeafReaderContext context, int fieldDocCount, Terms terms, Org.Apache.Lucene.Index.TermsEnum termsEnum, IList<TermAndState> collectedTerms)
        {
            DocIdSetBuilder builder = new DocIdSetBuilder(context.Reader().MaxDoc(), terms);
            PostingsEnum docs = null;
            // Handle the already-collected terms:
            if (collectedTerms.IsEmpty() == false)
            {
                Org.Apache.Lucene.Index.TermsEnum termsEnum2 = terms.GetEnumerator();
                foreach (TermAndState t in collectedTerms)
                {
                    termsEnum2.SeekExact(t.term, t.state);
                    docs = termsEnum2.Postings(docs, PostingsEnum.NONE);
                    builder.Add(docs);
                }
            }

            // Then keep filling the bit set with remaining terms:
            do
            {
                docs = termsEnum.Postings(docs, PostingsEnum.NONE);
                // If a term contains all docs with a value for the specified field, we can discard the
                // other terms and just use the dense term's postings:
                int docFreq = termsEnum.DocFreq();
                if (fieldDocCount == docFreq)
                {
                    TermStates termStates = new TermStates(searcher.GetTopReaderContext());
                    termStates.Register(termsEnum.TermState(), context.ord, docFreq, termsEnum.TotalTermFreq());
                    Query q = new ConstantScoreQuery(new TermQuery(new Term(this.pclass.query.field, termsEnum.Term()), termStates));
                    Weight weight = searcher.Rewrite(q).CreateWeight(searcher, scoreMode, Score());
                    return new WeightOrDocIdSetIterator(weight);
                }

                builder.Add(docs);
            }
            while (termsEnum.Next() != null);
            return new WeightOrDocIdSetIterator(builder.Build().GetEnumerator());
        }

        private readonly Org.Apache.Lucene.Search.MultiTermQuery query;
        private readonly float boost;
        private readonly Org.Apache.Lucene.Search.ScoreMode scoreMode;
        private readonly Org.Apache.Lucene.Search.IndexSearcher searcher;
        private readonly MultiTermQueryConstantScoreWrapper pclass;
        public AnonymousRewritingWeight(Org.Apache.Lucene.Search.MultiTermQuery query, float boost, Org.Apache.Lucene.Search.ScoreMode scoreMode, Org.Apache.Lucene.Search.IndexSearcher searcher, MultiTermQueryConstantScoreWrapper pclass) : base(query, boost, scoreMode, searcher)
        {
            this.query = query;
            this.boost = boost;
            this.scoreMode = scoreMode;
            this.searcher = searcher;
            this.pclass = pclass;
        }
    }
}