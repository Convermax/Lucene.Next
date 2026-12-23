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

namespace Lucene.Search;
/// <summary>
/// Java's {@code TopTermsRewrite<?>}: a rewrite with any kind of builder.
/// </summary>
public interface TopTermsRewrite
{
    int GetSize();
}

public abstract class TopTermsRewrite<B> : TermCollectingRewrite<B>, TopTermsRewrite
{
    private readonly int size;
    /// <summary>
    /// Create a TopTermsBooleanQueryRewrite for at most <code>size</code> terms.
    /// 
    /// <p>NOTE: if {@link IndexSearcher#getMaxClauseCount} is smaller than <code>size</code>, then it
    /// will be used instead.
    /// </summary>
    public TopTermsRewrite(int size)
    {
        this.size = size;
    }

    /// <summary>
    /// return the maximum priority queue size
    /// </summary>
    public virtual int GetSize()
    {
        return size;
    }

    /// <summary>
    /// return the maximum size of the priority queue (for boolean rewrites this is
    /// BooleanQuery#getMaxClauseCount).
    /// </summary>
    protected abstract int GetMaxSize();

    public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
    {
        int maxSize = Math.Min(size, GetMaxSize());
        Special.PriorityQueue<ScoreTerm> stQueue = new Special.PriorityQueue<ScoreTerm>();
        CollectTerms(indexSearcher.GetIndexReader(), query, new AnonymousTermCollector(stQueue, maxSize));
        B b = GetTopLevelBuilder();
        ScoreTerm[] scoreTerms = stQueue.ToArray();
        ArrayUtil.TimSort(scoreTerms,WrapperUtils.Create <ScoreTerm>((st1, st2) => st1.bytes.Get().CompareTo(st2.bytes.Get())));
        foreach (ScoreTerm st in scoreTerms)
        {
            Term term = new Term(query.field, st.bytes.ToBytesRef());
            // We allow negative term scores (fuzzy query does this, for example) while collecting the
            // terms,
            // but truncate such boosts to 0.0f when building the query:
            AddClause(b, term, st.termState.DocFreq(), Math.Max(0.0F, st.boost), st.termState); // add to query
        }

        return Build(b);
    }

    private sealed class AnonymousTermCollector : TermCollector
    {
        private readonly MaxNonCompetitiveBoostAttribute maxBoostAtt;
        private readonly Dictionary<BytesRef, ScoreTerm> visitedTerms = new Dictionary<BytesRef, ScoreTerm>();
        private Lucene.Index.TermsEnum termsEnum;
        private BoostAttribute boostAtt;
        private ScoreTerm st;
        public override void SetNextEnum(Lucene.Index.TermsEnum termsEnum)
        {
            this.termsEnum = termsEnum;
            if (Asserts.Enabled && !(CompareToLastTerm(null)))
                throw new InvalidOperationException("CompareToLastTerm(null)");
            // lazy init the initial ScoreTerm because comparator is not known on ctor:
            if (st == null)
                st = new ScoreTerm(new TermStates(topReaderContext));
            boostAtt = termsEnum.Attributes().AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        }

        // for assert:
        private BytesRefBuilder lastTerm;
        private Special.PriorityQueue<ScoreTerm> stQueue;
        private int maxSize;

        public AnonymousTermCollector(Special.PriorityQueue<ScoreTerm> stQueue, int maxSize)
        {
            this.stQueue = stQueue;
            this.maxSize = maxSize;
            maxBoostAtt = attributes.AddAttribute<MaxNonCompetitiveBoostAttribute>(typeof(MaxNonCompetitiveBoostAttribute));
        }

        private bool CompareToLastTerm(BytesRef t)
        {
            if (lastTerm == null && t != null)
            {
                lastTerm = new BytesRefBuilder();
                lastTerm.Append(t);
            }
            else if (t == null)
            {
                lastTerm = null;
            }
            else
            {
                if (Asserts.Enabled && !(lastTerm.Get().CompareTo(t) < 0))
                    throw new InvalidOperationException("lastTerm=" + lastTerm + " t=" + t);
                lastTerm.CopyBytes(t);
            }

            return true;
        }

        public override bool Collect(BytesRef bytes)
        {
            float boost = boostAtt.GetBoost();
            // make sure within a single seg we always collect
            // terms in order
            if (Asserts.Enabled && !(CompareToLastTerm(bytes)))
                throw new InvalidOperationException("CompareToLastTerm(bytes)");
            // System.out.println("TTR.collect term=" + bytes.utf8ToString() + " boost=" + boost + "
            // ord=" + readerContext.ord);
            // ignore uncompetitive hits
            if (stQueue.Count() == maxSize)
            {
                ScoreTerm peekedt = stQueue.Peek();
                if (boost < peekedt.boost)
                    return true;
                if (boost == peekedt.boost && bytes.CompareTo(peekedt.bytes.Get()) > 0)
                    return true;
            }

            ScoreTerm? t = visitedTerms.GetValueOrDefaultNullable(bytes);
            TermState state = termsEnum.TermState();
            if (Asserts.Enabled && !(state != null))
                throw new InvalidOperationException("state!=null");
            if (t != null)
            {
                // if the term is already in the PQ, only update docFreq of term in PQ
                if (Asserts.Enabled && !(t.boost == boost))
                    throw new InvalidOperationException("boost should be equal in all segment TermsEnums");
                t.termState.Register(state, readerContext.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
            }
            else
            {
                // add new entry in PQ, we must clone the term, else it may get overwritten!
                st.bytes.CopyBytes(bytes);
                st.boost = boost;
                visitedTerms.Put(st.bytes.Get(), st);
                if (Asserts.Enabled && !(st.termState.DocFreq() == 0))
                    throw new InvalidOperationException("st.termState.DocFreq()==0");
                st.termState.Register(state, readerContext.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                stQueue.Offer(st);
                // possibly drop entries from queue
                if (stQueue.Count() > maxSize)
                {
                    st = stQueue.Poll();
                    visitedTerms.Remove(st.bytes.Get());
                    // reset the termstate!
                    st.termState.Clear();
                }
                else
                {
                    st = new ScoreTerm(new TermStates(topReaderContext));
                }

                if (Asserts.Enabled && !(stQueue.Count() <= maxSize))
                    throw new InvalidOperationException("the PQ size must be limited to maxSize");
                // set maxBoostAtt with values to help FuzzyTermsEnum to optimize
                if (stQueue.Count() == maxSize)
                {
                    t = stQueue.Peek();
                    maxBoostAtt.SetMaxNonCompetitiveBoost(t.boost);
                    maxBoostAtt.SetCompetitiveTerm(t.bytes.Get());
                }
            }

            return true;
        }
    }

    public override int GetHashCode()
    {
        return 31 * size;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        TopTermsRewrite<B> other = (TopTermsRewrite<B>)(obj);
        if (size != other.size)
            return false;
        return true;
    }

    internal sealed class ScoreTerm : IComparable<ScoreTerm>
    {
        public readonly BytesRefBuilder bytes = new BytesRefBuilder();
        public float boost;
        public readonly TermStates termState;
        public ScoreTerm(TermStates termState)
        {
            this.termState = termState;
        }

        public int CompareTo(ScoreTerm other)
        {
            if (this.boost == other.boost)
                return other.bytes.Get().CompareTo(this.bytes.Get());
            else
                return FloatUtils.Compare(this.boost, other.boost);
        }
    }
}