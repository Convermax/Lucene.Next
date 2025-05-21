using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Search.Similarities;
using static Org.Apache.Lucene.Search.Similarities.Similarity;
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
public class MultiPhraseQuery : Query
{
    /// <summary>
    /// A builder for multi-phrase queries
    /// </summary>
    public class Builder
    {
        // becomes non-null on first add() then is unmodified
        private string field;
        private readonly List<Term[]> termArrays;
        private readonly IntArrayList positions;
        private int slop;
        /// <summary>
        /// Default constructor.
        /// </summary>
        public Builder()
        {
            this.field = null;
            this.termArrays = new List();
            this.positions = new IntArrayList();
            this.slop = 0;
        }

        /// <summary>
        /// Copy constructor: this will create a builder that has the same configuration as the provided
        /// builder.
        /// </summary>
        public Builder(MultiPhraseQuery multiPhraseQuery)
        {
            this.field = multiPhraseQuery.field;
            int length = multiPhraseQuery.termArrays.Length;
            this.termArrays = new List(length);
            this.positions = new IntArrayList(length);
            for (int i = 0; i < length; ++i)
            {
                this.termArrays.Add(multiPhraseQuery.termArrays[i]);
                this.positions.Add(multiPhraseQuery.positions[i]);
            }

            this.slop = multiPhraseQuery.slop;
        }

        /// <summary>
        /// Sets the phrase slop for this query.
        /// </summary>
        /// <remarks>@seePhraseQuery#getSlop()</remarks>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder SetSlop(int s)
        {
            if (s < 0)
            {
                throw new ArgumentException("slop value cannot be negative");
            }

            slop = s;
            return this;
        }

        /// <summary>
        /// Add a single term at the next position in the phrase.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term term)
        {
            return Add(new Term[] { term });
        }

        /// <summary>
        /// Add multiple terms at the next position in the phrase. Any of the terms may match (a
        /// disjunction). The array is not copied or mutated, the caller should consider it immutable
        /// subsequent to calling this method.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term[] terms)
        {
            int position = 0;
            if (positions.Count() > 0)
                position = positions[positions.Count() - 1] + 1;
            return Add(terms, position);
        }

        /// <summary>
        /// Allows to specify the relative position of terms within the phrase. The array is not copied
        /// or mutated, the caller should consider it immutable subsequent to calling this method.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term[] terms, int position)
        {
            Objects.RequireNonNull(terms, "Term array must not be null");
            if (termArrays.Count == 0)
                field = terms[0].Field();
            foreach (Term term in terms)
            {
                if (!term.Field().Equals(field))
                {
                    throw new ArgumentException("All phrase terms must be in the same field (" + field + "): " + term);
                }
            }

            termArrays.Add(terms);
            positions.Add(position);
            return this;
        }

        /// <summary>
        /// Builds a {@link MultiPhraseQuery}.
        /// </summary>
        public virtual MultiPhraseQuery Build()
        {
            Term[][] termArraysArray = termArrays.ToArray(new Term[termArrays.Count][]);
            return new MultiPhraseQuery(field, termArraysArray, positions.ToArray(), slop);
        }
    }

    private readonly string field;
    private readonly Term[][] termArrays;
    private readonly int[] positions;
    private readonly int slop;
    private MultiPhraseQuery(string field, Term[][] termArrays, int[] positions, int slop)
    {
        // No argument checks here since they are provided by the MultiPhraseQuery.Builder
        this.field = field;
        this.termArrays = termArrays;
        this.positions = positions;
        this.slop = slop;
    }

    /// <summary>
    /// Sets the phrase slop for this query.
    /// </summary>
    /// <remarks>@seePhraseQuery#getSlop()</remarks>
    public virtual int GetSlop()
    {
        return slop;
    }

    /// <summary>
    /// Returns the arrays of arrays of terms in the multi-phrase. Do not modify!
    /// </summary>
    public virtual Term[][] GetTermArrays()
    {
        return termArrays;
    }

    /// <summary>
    /// Returns the relative positions of terms in this phrase. Do not modify!
    /// </summary>
    public virtual int[] GetPositions()
    {
        return positions;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (termArrays.Length == 0)
        {
            return new MatchNoDocsQuery("empty MultiPhraseQuery");
        }
        else if (termArrays.Length == 1)
        {
            // optimize one-term case
            Term[] terms = termArrays[0];
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            foreach (Term term in terms)
            {
                builder.Add(new TermQuery(term), BooleanClause.Occur.SHOULD);
            }

            return builder.Build();
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field) == false)
        {
            return;
        }

        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
        foreach (Term[] terms in termArrays)
        {
            QueryVisitor sv = v.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
            sv.ConsumeTerms(this, terms);
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Dictionary<Term, TermStates> termStates = new Dictionary();
        return new AnonymousPhraseWeight(this, field, searcher, scoreMode, this, termStates, boost);
    }

    private sealed class AnonymousPhraseWeight : PhraseWeight
    {
        protected override Similarity.SimScorer GetStats(IndexSearcher searcher)
        {
            // compute idf
            List<TermStatistics> allTermStats = new List();
            foreach (Term[] terms in this.pclass.termArrays)
            {
                foreach (Term term in terms)
                {
                    TermStates ts = termStates[term];
                    if (ts == null)
                    {
                        ts = TermStates.Build(searcher, term, scoreMode.NeedsScores());
                        termStates.Put(term, ts);
                    }

                    if (scoreMode.NeedsScores() && ts.DocFreq() > 0)
                    {
                        allTermStats.Add(searcher.TermStatistics(term, ts.DocFreq(), ts.TotalTermFreq()));
                    }
                }
            }

            if (allTermStats.IsEmpty())
            {
                // none of the terms were found, we won't use sim at all
                return null;
            }
            else
            {
                return similarity.Scorer(boost, searcher.CollectionStatistics(field), allTermStats.ToArray(new TermStatistics[allTermStats.Count]));
            }
        }

        protected override PhraseMatcher GetPhraseMatcher(LeafReaderContext context, Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer, bool exposeOffsets)
        {
            if (!(this.pclass.termArrays.length != 0))
                Debug.Fail("termArrays.length!=0");
            LeafReader reader = context.Reader();
            PhraseQuery.PostingsAndFreq[] postingsFreqs = new PhraseQuery.PostingsAndFreq[this.pclass.termArrays.length];
            Terms fieldTerms = reader.Terms(field);
            if (fieldTerms == null)
            {
                return null;
            }

            // TODO: move this check to createWeight to happen earlier to the user?
            if (fieldTerms.HasPositions() == false)
            {
                throw new InvalidOperationException("field \"" + field + "\" was indexed without position data;" + " cannot run MultiPhraseQuery (phrase=" + GetQuery() + ")");
            }

            // Reuse single TermsEnum below:
            Org.Apache.Lucene.Index.TermsEnum termsEnum = fieldTerms.GetEnumerator();
            float totalMatchCost = 0;
            for (int pos = 0; pos < postingsFreqs.Length; pos++)
            {
                Term[] terms = this.pclass.termArrays[pos];
                IList<PostingsEnum> postings = new List();
                foreach (Term term in terms)
                {
                    IOSupplier<TermState> supplier = termStates[term][context];
                    TermState termState = supplier == null ? null : supplier.Get();
                    if (termState != null)
                    {
                        termsEnum.SeekExact(term.Bytes(), termState);
                        postings.Add(termsEnum.Postings(null, exposeOffsets ? PostingsEnum.ALL : PostingsEnum.POSITIONS));
                        totalMatchCost += PhraseQuery.TermPositionsCost(termsEnum);
                    }
                }

                if (postings.IsEmpty())
                {
                    return null;
                }

                PostingsEnum postingsEnum;
                if (postings.Count == 1)
                {
                    postingsEnum = postings[0];
                }
                else
                {
                    postingsEnum = exposeOffsets ? new UnionFullPostingsEnum(postings) : new UnionPostingsEnum(postings);
                }

                postingsFreqs[pos] = new PhraseQuery.PostingsAndFreq(postingsEnum, new SlowImpactsEnum(postingsEnum), this.pclass.positions[pos], terms);
            }

            // sort by increasing docFreq order
            if (this.pclass.slop == 0)
            {
                ArrayUtil.TimSort(postingsFreqs);
                return new ExactPhraseMatcher(postingsFreqs, scoreMode, scorer, totalMatchCost);
            }
            else
            {
                return new SloppyPhraseMatcher(postingsFreqs, this.pclass.slop, scoreMode, scorer, totalMatchCost, exposeOffsets);
            }
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly string field;
        private readonly Org.Apache.Lucene.Search.IndexSearcher searcher;
        private readonly Org.Apache.Lucene.Search.ScoreMode scoreMode;
        private readonly MultiPhraseQuery pclass;
        private readonly Dictionary<Term, TermStates> termStates;
        private readonly float boost;
        public AnonymousPhraseWeight(Org.Apache.Lucene.Search.Query query, string field, Org.Apache.Lucene.Search.IndexSearcher searcher, Org.Apache.Lucene.Search.ScoreMode scoreMode, MultiPhraseQuery pclass, Dictionary<Term, TermStates> termStates, float boost) : base(query, field, searcher, scoreMode)
        {
            this.field = field;
            this.searcher = searcher;
            this.scoreMode = scoreMode;
            this.pclass = pclass;
            this.termStates = termStates;
            this.boost = boost;
        }
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string f)
    {
        StringBuilder buffer = new StringBuilder();
        if (field == null || !field.Equals(f))
        {
            buffer.Append(field);
            buffer.Append(":");
        }

        buffer.Append("\"");
        int lastPos = -1;
        for (int i = 0; i < termArrays.Length; ++i)
        {
            Term[] terms = termArrays[i];
            int position = positions[i];
            if (i != 0)
            {
                buffer.Append(" ");
                for (int j = 1; j < (position - lastPos); j++)
                {
                    buffer.Append("? ");
                }
            }

            if (terms.Length > 1)
            {
                buffer.Append("(");
                for (int j = 0; j < terms.Length; j++)
                {
                    buffer.Append(terms[j].Text());
                    if (j < terms.Length - 1)
                        buffer.Append(" ");
                }

                buffer.Append(")");
            }
            else
            {
                buffer.Append(terms[0].Text());
            }

            lastPos = position;
        }

        buffer.Append("\"");
        if (slop != 0)
        {
            buffer.Append("~");
            buffer.Append(slop);
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Returns true if <code>o</code> is equal to this.
    /// </summary>
    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(MultiPhraseQuery other)
    {
        return this.slop == other.slop && TermArraysEquals(this.termArrays, other.termArrays) && DummyArrays.Equals(this.positions, other.positions);
    }

    /// <summary>
    /// Returns a hash code value for this object.
    /// </summary>
    public override int GetHashCode()
    {
        return ClassHash() ^ slop ^ TermArraysHashCode() ^ DummyArrays.GetHashCode(positions);
    }

    // Breakout calculation of the termArrays hashcode
    private int TermArraysHashCode()
    {
        int hashCode = 1;
        foreach (Term[] termArray in termArrays)
        {
            hashCode = 31 * hashCode + (termArray == null ? 0 : DummyArrays.GetHashCode(termArray));
        }

        return hashCode;
    }

    // Breakout calculation of the termArrays equals
    private bool TermArraysEquals(Term[][] termArrays1, Term[][] termArrays2)
    {
        if (termArrays1.Length != termArrays2.Length)
        {
            return false;
        }

        for (int i = 0; i < termArrays1.Length; ++i)
        {
            Term[] termArray1 = termArrays1[i];
            Term[] termArray2 = termArrays2[i];
            if (!(termArray1 == null ? termArray2 == null : DummyArrays.Equals(termArray1, termArray2)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Takes the logical union of multiple PostingsEnum iterators.
    /// 
    /// <p>Note: positions are merged during freq()
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class UnionPostingsEnum : PostingsEnum
    {
        /// <summary>
        /// queue ordered by docid
        /// </summary>
        internal readonly DocsQueue docsQueue;
        /// <summary>
        /// cost of this enum: sum of its subs
        /// </summary>
        internal readonly long cost;
        /// <summary>
        /// queue ordered by position for current doc
        /// </summary>
        internal readonly PositionsQueue posQueue = new PositionsQueue();
        /// <summary>
        /// current doc posQueue is working
        /// </summary>
        internal int posQueueDoc = -2;
        /// <summary>
        /// list of subs (unordered)
        /// </summary>
        internal readonly PostingsEnum[] subs;
        public UnionPostingsEnum(Collection<PostingsEnum> subs)
        {
            docsQueue = new DocsQueue(subs.Count);
            long cost = 0;
            foreach (PostingsEnum sub in subs)
            {
                docsQueue.Add(sub);
                cost += sub.Cost();
            }

            this.cost = cost;
            this.subs = subs.ToArray(new PostingsEnum[subs.Count]);
        }

        public override int Freq()
        {
            int doc = DocID();
            if (doc != posQueueDoc)
            {
                posQueue.Clear();
                foreach (PostingsEnum sub in subs)
                {
                    if (sub.DocID() == doc)
                    {
                        int freq = sub.Freq();
                        for (int i = 0; i < freq; i++)
                        {
                            posQueue.Add(sub.NextPosition());
                        }
                    }
                }

                posQueue.Sort();
                posQueueDoc = doc;
            }

            return posQueue.Count();
        }

        public override int NextPosition()
        {
            return posQueue.Next();
        }

        public override int DocID()
        {
            return docsQueue.Top().DocID();
        }

        public override int NextDoc()
        {
            PostingsEnum top = docsQueue.Top();
            int doc = top.DocID();
            do
            {
                top.NextDoc();
                top = docsQueue.UpdateTop();
            }
            while (top.DocID() == doc);
            return top.DocID();
        }

        public override int Advance(int target)
        {
            PostingsEnum top = docsQueue.Top();
            do
            {
                top.Advance(target);
                top = docsQueue.UpdateTop();
            }
            while (top.DocID() < target);
            return top.DocID();
        }

        public override long Cost()
        {
            return cost;
        }

        public override int StartOffset()
        {
            // offsets are unsupported
            return -1;
        }

        public override int EndOffset()
        {
            // offsets are unsupported
            return -1;
        }

        public override BytesRef GetPayload()
        {
            // payloads are unsupported
            return null;
        }

        /// <summary>
        /// disjunction of postings ordered by docid.
        /// </summary>
        internal class DocsQueue : PriorityQueue<PostingsEnum>
        {
            internal DocsQueue(int size) : base(size)
            {
            }

            public override bool LessThan(PostingsEnum a, PostingsEnum b)
            {
                return a.DocID() < b.DocID();
            }
        }

        /// <summary>
        /// queue of terms for a single document. its a sorted array of all the positions from all the
        /// postings
        /// </summary>
        internal class PositionsQueue
        {
            private int arraySize = 16;
            private int index = 0;
            private int size = 0;
            private int[] array = new int[arraySize];
            internal virtual void Add(int i)
            {
                if (size == arraySize)
                    GrowArray();
                array[size++] = i;
            }

            internal virtual int Next()
            {
                return array[index++];
            }

            internal virtual void Sort()
            {
                DummyArrays.Sort(array, index, size);
            }

            internal virtual void Clear()
            {
                index = 0;
                size = 0;
            }

            internal virtual int Size()
            {
                return size;
            }

            private void GrowArray()
            {
                int[] newArray = new int[arraySize * 2];
                Array.Copy(array, 0, newArray, 0, arraySize);
                array = newArray;
                arraySize *= 2;
            }
        }
    }

    internal class PostingsAndPosition
    {
        internal readonly PostingsEnum pe;
        internal int pos;
        internal int upto;
        internal PostingsAndPosition(PostingsEnum pe)
        {
            this.pe = pe;
        }
    }

    /// <summary>
    /// Slower version of UnionPostingsEnum that delegates offsets and positions, for use by
    /// MatchesIterator
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class UnionFullPostingsEnum : UnionPostingsEnum
    {
        internal int freq = -1;
        internal bool started = false;
        internal readonly PriorityQueue<PostingsAndPosition> posQueue;
        internal readonly Collection<PostingsAndPosition> subs;
        public UnionFullPostingsEnum(IList<PostingsEnum> subs) : base(subs)
        {
            this.posQueue = new AnonymousPriorityQueue(subs.Count);
            this.subs = new List();
            foreach (PostingsEnum pe in subs)
            {
                this.subs.Add(new PostingsAndPosition(pe));
            }
        }

        private sealed class AnonymousPriorityQueue : PriorityQueue<PostingsAndPosition>
        {
            protected override bool LessThan(PostingsAndPosition a, PostingsAndPosition b)
            {
                return a.pos < b.pos;
            }
        }

        public override int Freq()
        {
            int doc = DocID();
            if (doc == posQueueDoc)
            {
                return freq;
            }

            freq = 0;
            started = false;
            posQueue.Clear();
            foreach (PostingsAndPosition pp in subs)
            {
                if (pp.pe.DocID() == doc)
                {
                    pp.pos = pp.pe.NextPosition();
                    pp.upto = pp.pe.Freq();
                    posQueue.Add(pp);
                    freq += pp.upto;
                }
            }

            return freq;
        }

        public override int NextPosition()
        {
            if (started == false)
            {
                started = true;
                return posQueue.Top().pos;
            }

            if (posQueue.Top().upto == 1)
            {
                posQueue.Pop();
                return posQueue.Top().pos;
            }

            posQueue.Top().pos = posQueue.Top().pe.NextPosition();
            posQueue.Top().upto--;
            posQueue.UpdateTop();
            return posQueue.Top().pos;
        }

        public override int StartOffset()
        {
            return posQueue.Top().pe.StartOffset();
        }

        public override int EndOffset()
        {
            return posQueue.Top().pe.EndOffset();
        }

        public override BytesRef GetPayload()
        {
            return posQueue.Top().pe.GetPayload();
        }
    }
}
