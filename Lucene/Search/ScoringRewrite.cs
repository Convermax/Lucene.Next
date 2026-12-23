using Lucene.Index;
using static Lucene.Search.MultiTermQuery;
using Lucene.Util;
using static Lucene.Util.BytesRefHash;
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
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public abstract class ScoringRewrite<B> : TermCollectingRewrite<B>
{
    /// <summary>
    /// A rewrite method that first translates each term into {@link BooleanClause.Occur#SHOULD} clause
    /// in a BooleanQuery, and keeps the scores as computed by the query. Note that typically such
    /// scores are meaningless to the user, and require non-trivial CPU to compute, so it's almost
    /// always better to use {@link MultiTermQuery#CONSTANT_SCORE_BLENDED_REWRITE} or {@link
    /// MultiTermQuery#CONSTANT_SCORE_REWRITE} instead.
    /// 
    /// <p><b>NOTE</b>: This rewrite method will hit {@link IndexSearcher.TooManyClauses} if the number
    /// of terms exceeds {@link IndexSearcher#getMaxClauseCount}.
    /// </summary>
    public static readonly ScoringRewrite<BooleanQuery.Builder> SCORING_BOOLEAN_REWRITE = new AnonymousScoringRewrite();
    private sealed class AnonymousScoringRewrite : ScoringRewrite<BooleanQuery.Builder>
    {
        protected override BooleanQuery.Builder GetTopLevelBuilder()
        {
            return new BooleanQuery.Builder();
        }

        protected override Query Build(BooleanQuery.Builder builder)
        {
            return builder.Build();
        }

        protected override void AddClause(BooleanQuery.Builder topLevel, Term term, int docCount, float boost, TermStates states)
        {
            TermQuery tq = new TermQuery(term, states);
            topLevel.Add(new BoostQuery(tq, boost), BooleanClause.Occur.SHOULD);
        }

        // Kept in the stack trace of the exception, as in Java, whose traces show inlined methods too.
        [MethodImpl(MethodImplOptions.NoInlining)]
        protected override void CheckMaxClauseCount(int count)
        {
            if (count > IndexSearcher.GetMaxClauseCount())
                throw new IndexSearcher.TooManyClauses();
        }
    }

    /// <summary>
    /// Like {@link #SCORING_BOOLEAN_REWRITE} except scores are not computed. Instead, each matching
    /// document receives a constant score equal to the query's boost.
    /// 
    /// <p><b>NOTE</b>: This rewrite method will hit {@link IndexSearcher.TooManyClauses} if the number
    /// of terms exceeds {@link IndexSearcher#getMaxClauseCount}.
    /// </summary>
    public static readonly Lucene.Search.MultiTermQuery.RewriteMethod CONSTANT_SCORE_BOOLEAN_REWRITE = new AnonymousLuceneSearchMultiTermQueryRewriteMethod();
    private sealed class AnonymousLuceneSearchMultiTermQueryRewriteMethod : Lucene.Search.MultiTermQuery.RewriteMethod
    {
        public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            Query bq = SCORING_BOOLEAN_REWRITE.Rewrite(indexSearcher, query);
            // strip the scores off
            return new ConstantScoreQuery(bq);
        }
    }

    /// <summary>
    /// This method is called after every new term to check if the number of max clauses (e.g. in
    /// BooleanQuery) is not exceeded. Throws the corresponding {@link RuntimeException}.
    /// </summary>
    protected abstract void CheckMaxClauseCount(int count);
    public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
    {
        IndexReader reader = indexSearcher.GetIndexReader();
        B builder = GetTopLevelBuilder();
        ParallelArraysTermCollector col = new ParallelArraysTermCollector(this);
        CollectTerms(reader, query, col);
        int size = col.terms.Size();
        if (size > 0)
        {
            int[] sort = col.terms.Sort();
            float[] boost = col.array.boost;
            TermStates[] termStates = col.array.termState;
            for (int i = 0; i < size; i++)
            {
                int pos = sort[i];
                Term term = new Term(query.GetField(), col.terms.Get(pos, new BytesRef()));
                if (Asserts.Enabled && !(reader.DocFreq(term) == termStates[pos].DocFreq()))
                    throw new InvalidOperationException("reader.DocFreq(term)==termStates[pos].DocFreq()");
                AddClause(builder, term, termStates[pos].DocFreq(), boost[pos], termStates[pos]);
            }
        }

        return Build(builder);
    }

    internal sealed class ParallelArraysTermCollector : TermCollector
    {
        internal readonly TermFreqBoostByteStart array = new TermFreqBoostByteStart(16);
        internal readonly BytesRefHash terms;
        internal Lucene.Index.TermsEnum termsEnum;
        private BoostAttribute boostAtt;
        private readonly ScoringRewrite<B> pclass;

        public ParallelArraysTermCollector(ScoringRewrite<B> pclass)
        {
            this.pclass = pclass;
            terms = new BytesRefHash(new ByteBlockPool(new ByteBlockPool.DirectAllocator()), 16, array);
        }

        public override void SetNextEnum(Lucene.Index.TermsEnum termsEnum)
        {
            this.termsEnum = termsEnum;
            this.boostAtt = termsEnum.Attributes().AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        }

        public override bool Collect(BytesRef bytes)
        {
            int e = terms.Add(bytes);
            TermState state = termsEnum.TermState();
            if (Asserts.Enabled && !(state != null))
                throw new InvalidOperationException("state!=null");
            if (e < 0)
            {
                // duplicate term: update docFreq
                int pos = (-e) - 1;
                array.termState[pos].Register(state, readerContext.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                if (Asserts.Enabled && !(array.boost[pos] == boostAtt.GetBoost()))
                    throw new InvalidOperationException("boost should be equal in all segment TermsEnums");
            }
            else
            {
                // new entry: we populate the entry initially
                array.boost[e] = boostAtt.GetBoost();
                array.termState[e] = new TermStates(topReaderContext, state, readerContext.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                this.pclass.CheckMaxClauseCount(terms.Size());
            }

            return true;
        }
    }

    /// <summary>
    /// Special implementation of BytesStartArray that keeps parallel arrays for boost and docFreq
    /// </summary>
    internal sealed class TermFreqBoostByteStart : Lucene.Util.BytesRefHash.DirectBytesStartArray
    {
        internal float[] boost;
        internal TermStates[] termState;
        public TermFreqBoostByteStart(int initSize) : base(initSize)
        {
        }

        public override int[] Init()
        {
            int[] ord = base.Init();
            boost = new float[ArrayUtil.Oversize(ord.Length, sizeof(float))];
            termState = new TermStates[ArrayUtil.Oversize(ord.Length, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            if (Asserts.Enabled && !(termState.Length >= ord.Length && boost.Length >= ord.Length))
                throw new InvalidOperationException("termState.length>=ord.length&&boost.length>=ord.length");
            return ord;
        }

        public override int[] Grow()
        {
            int[] ord = base.Grow();
            boost = ArrayUtil.Grow(boost, ord.Length);
            if (termState.Length < ord.Length)
            {
                TermStates[] tmpTermState = new TermStates[ArrayUtil.Oversize(ord.Length, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
                Array.Copy(termState, 0, tmpTermState, 0, termState.Length);
                termState = tmpTermState;
            }

            if (Asserts.Enabled && !(termState.Length >= ord.Length && boost.Length >= ord.Length))
                throw new InvalidOperationException("termState.length>=ord.length&&boost.length>=ord.length");
            return ord;
        }

        public override int[] Clear()
        {
            boost = null;
            termState = null;
            return base.Clear();
        }
    }
}
