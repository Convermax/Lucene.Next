using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public sealed class SpanOrQuery : SpanQuery
{
    private IList<SpanQuery> clauses;
    private string field;
    /// <summary>
    /// Construct a SpanOrQuery merging the provided clauses. All clauses must have the same field.
    /// </summary>
    public SpanOrQuery(params SpanQuery[] clauses)
    {
        this.clauses = new List<SpanQuery>(clauses.Length);
        foreach (SpanQuery seq in clauses)
        {
            AddClause(seq);
        }
    }

    /// <summary>
    /// Adds a clause to this query
    /// </summary>
    private void AddClause(SpanQuery clause)
    {
        if (field == null)
        {
            field = clause.GetField();
        }
        else if (clause.GetField() != null && !clause.GetField().Equals(field))
        {
            throw new ArgumentException("Clauses must have same field.");
        }

        this.clauses.Add(clause);
    }

    /// <summary>
    /// Return the clauses whose spans are matched.
    /// </summary>
    public SpanQuery[] GetClauses()
    {
        return clauses.ToArray();
    }

    public override string GetField()
    {
        return field;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanOrQuery rewritten = new SpanOrQuery();
        bool actuallyRewritten = false;
        for (int i = 0; i < clauses.Count; i++)
        {
            SpanQuery c = clauses[i];
            SpanQuery query = (SpanQuery)(c.Rewrite(indexSearcher));
            actuallyRewritten |= query != c;
            rewritten.AddClause(query);
        }

        if (actuallyRewritten)
        {
            return rewritten;
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()) == false)
        {
            return;
        }

        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
        foreach (SpanQuery q in clauses)
        {
            q.Visit(v);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanOr([");
        IPeekableEnumerator<SpanQuery> i = clauses.GetEnumerator().AsPeekable();
        while (i.HasNext())
        {
            SpanQuery clause = i.Next();
            buffer.Append(clause.ToString(field));
            if (i.HasNext())
            {
                buffer.Append(", ");
            }
        }

        buffer.Append("])");
        return buffer.ToString();
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && Enumerable.SequenceEqual(clauses, ((SpanOrQuery)(other)).clauses);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ Objects.Hash(clauses);
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        List<SpanWeight> subWeights = new List<SpanWeight>(clauses.Count);
        foreach (SpanQuery q in clauses)
        {
            subWeights.Add(q.CreateWeight(searcher, scoreMode, boost));
        }

        return new SpanOrWeight(this, searcher, scoreMode.NeedsScores() ? GetTermStates(subWeights) : null, subWeights, boost);
    }

    /// <summary>
    /// Creates SpanOrQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanOrWeight : SpanWeight
    {
        internal readonly IList<SpanWeight> subWeights;
        public SpanOrWeight(SpanOrQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> terms, IList<SpanWeight> subWeights, float boost) : base(pclass, searcher, terms, boost)
        {
            this.pclass = pclass;
            this.subWeights = subWeights;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            foreach (Weight w in subWeights)
            {
                if (w.IsCacheable(ctx) == false)
                    return false;
            }

            return true;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            foreach (SpanWeight w in subWeights)
            {
                w.ExtractTermStates(contexts);
            }
        }

        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            List<Spans> subSpans = new List<Spans>(this.pclass.clauses.Count);
            foreach (SpanWeight w in subWeights)
            {
                Spans spans = w.GetSpans(context, requiredPostings);
                if (spans != null)
                {
                    subSpans.Add(spans);
                }
            }

            if (subSpans.Count == 0)
            {
                return null;
            }
            else if (subSpans.Count == 1)
            {
                return subSpans[0];
            }

            SpanDisiPriorityQueue byDocQueue = new SpanDisiPriorityQueue(subSpans.Count);
            foreach (Spans spans in subSpans)
            {
                byDocQueue.Add(new SpanDisiWrapper(spans));
            }

            PriorityQueue<Spans> byPositionQueue = PriorityQueue.UsingComparator(subSpans.Count, Comparator.ComparingInt<Spans>(spans => spans.StartPosition()).ThenComparingInt(spans => spans.EndPosition()));
            return new AnonymousSpans(byDocQueue, byPositionQueue, subSpans);
        }

        private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
        {
            public override bool Matches()
            {
                return this.aclass.TwoPhaseCurrentDocMatches();
            }

            public override float MatchCost()
            {
                return matchCost;
            }

            private readonly Lucene.Search.DocIdSetIterator approximation;
            private readonly float matchCost;
            private readonly AnonymousSpans aclass;
            public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, float matchCost, AnonymousSpans aclass) : base(approximation)
            {
                this.matchCost = matchCost;
                this.aclass = aclass;
            }
        }

        private sealed class AnonymousSpans : Spans
        {
            internal Spans topPositionSpans = null;
            public override int NextDoc()
            {
                topPositionSpans = null;
                SpanDisiWrapper topDocSpans = byDocQueue.Top();
                int currentDoc = topDocSpans.doc;
                do
                {
                    topDocSpans.doc = topDocSpans.iterator.NextDoc();
                    topDocSpans = byDocQueue.UpdateTop();
                }
                while (topDocSpans.doc == currentDoc);
                return topDocSpans.doc;
            }

            public override int Advance(int target)
            {
                topPositionSpans = null;
                SpanDisiWrapper topDocSpans = byDocQueue.Top();
                do
                {
                    topDocSpans.doc = topDocSpans.iterator.Advance(target);
                    topDocSpans = byDocQueue.UpdateTop();
                }
                while (topDocSpans.doc < target);
                return topDocSpans.doc;
            }

            public override int DocID()
            {
                SpanDisiWrapper topDocSpans = byDocQueue.Top();
                return topDocSpans.doc;
            }

            public override TwoPhaseIterator AsTwoPhaseIterator()
            {
                // See also DisjunctionScorer.asTwoPhaseIterator()
                float sumMatchCost = 0;
                long sumApproxCost = 0;
                foreach (SpanDisiWrapper w in byDocQueue)
                {
                    if (w.twoPhaseView != null)
                    {
                        long costWeight = (w.cost <= 1) ? 1 : w.cost;
                        sumMatchCost += w.twoPhaseView.MatchCost() * costWeight;
                        sumApproxCost += costWeight;
                    }
                }

                if (sumApproxCost == 0)
                {
                    // no sub spans supports approximations
                    ComputePositionsCost();
                    return null;
                }

                float matchCost = sumMatchCost / sumApproxCost;
                return new AnonymousTwoPhaseIterator(new SpanDisjunctionDISIApproximation(byDocQueue), matchCost, this);
            }

            internal float positionsCost = -1;
            internal void ComputePositionsCost()
            {
                float sumPositionsCost = 0;
                long sumCost = 0;
                foreach (SpanDisiWrapper w in byDocQueue)
                {
                    long costWeight = (w.cost <= 1) ? 1 : w.cost;
                    sumPositionsCost += w.spans.PositionsCost() * costWeight;
                    sumCost += costWeight;
                }

                positionsCost = sumPositionsCost / sumCost;
            }

            public override float PositionsCost()
            {
                // This may be called when asTwoPhaseIterator returned null,
                // which happens when none of the sub spans supports approximations.
                if (Asserts.Enabled && !(positionsCost > 0))
                    throw new InvalidOperationException("positionsCost>0");
                return positionsCost;
            }

            internal int lastDocTwoPhaseMatched = -1;
            internal bool TwoPhaseCurrentDocMatches()
            {
                SpanDisiWrapper listAtCurrentDoc = byDocQueue.TopList();
                // remove the head of the list as long as it does not match
                int currentDoc = listAtCurrentDoc.doc;
                while (listAtCurrentDoc.twoPhaseView != null)
                {
                    if (listAtCurrentDoc.twoPhaseView.Matches())
                    {
                        // use this spans for positions at current doc:
                        listAtCurrentDoc.lastApproxMatchDoc = currentDoc;
                        break;
                    }

                    // do not use this spans for positions at current doc:
                    listAtCurrentDoc.lastApproxNonMatchDoc = currentDoc;
                    listAtCurrentDoc = listAtCurrentDoc.next;
                    if (listAtCurrentDoc == null)
                    {
                        return false;
                    }
                }

                lastDocTwoPhaseMatched = currentDoc;
                topPositionSpans = null;
                return true;
            }

            internal void FillPositionQueue()
            {
                // called at first nextStartPosition
                if (Asserts.Enabled && !(byPositionQueue.Count() == 0))
                    throw new InvalidOperationException("byPositionQueue.Count==0");
                // add all matching Spans at current doc to byPositionQueue
                SpanDisiWrapper listAtCurrentDoc = byDocQueue.TopList();
                while (listAtCurrentDoc != null)
                {
                    Spans spansAtDoc = listAtCurrentDoc.spans;
                    if (lastDocTwoPhaseMatched == listAtCurrentDoc.doc)
                    {
                        // matched by DisjunctionDisiApproximation
                        if (listAtCurrentDoc.twoPhaseView != null)
                        {
                            // matched by approximation
                            if (listAtCurrentDoc.lastApproxNonMatchDoc == listAtCurrentDoc.doc)
                            {
                                // matches() returned false
                                spansAtDoc = null;
                            }
                            else
                            {
                                if (listAtCurrentDoc.lastApproxMatchDoc != listAtCurrentDoc.doc)
                                {
                                    if (!listAtCurrentDoc.twoPhaseView.Matches())
                                    {
                                        spansAtDoc = null;
                                    }
                                }
                            }
                        }
                    }

                    if (spansAtDoc != null)
                    {
                        if (Asserts.Enabled && !(spansAtDoc.DocID() == listAtCurrentDoc.doc))
                            throw new InvalidOperationException("spansAtDoc.DocID()==listAtCurrentDoc.doc");
                        if (Asserts.Enabled && !(spansAtDoc.StartPosition() == -1))
                            throw new InvalidOperationException("spansAtDoc.StartPosition()==-1");
                        spansAtDoc.NextStartPosition();
                        if (Asserts.Enabled && !(spansAtDoc.StartPosition() != NO_MORE_POSITIONS))
                            throw new InvalidOperationException("spansAtDoc.StartPosition()!=NO_MORE_POSITIONS");
                        byPositionQueue.Add(spansAtDoc);
                    }

                    listAtCurrentDoc = listAtCurrentDoc.next;
                }

                if (Asserts.Enabled && !(byPositionQueue.Count() > 0))
                    throw new InvalidOperationException("byPositionQueue.Count>0");
            }

            public override int NextStartPosition()
            {
                if (topPositionSpans == null)
                {
                    byPositionQueue.Clear();
                    // fills byPositionQueue at first position
                    FillPositionQueue();
                    topPositionSpans = byPositionQueue.Top();
                }
                else
                {
                    topPositionSpans.NextStartPosition();
                    topPositionSpans = byPositionQueue.UpdateTop();
                }

                return topPositionSpans.StartPosition();
            }

            public override int StartPosition()
            {
                return topPositionSpans == null ? -1 : topPositionSpans.StartPosition();
            }

            public override int EndPosition()
            {
                return topPositionSpans == null ? -1 : topPositionSpans.EndPosition();
            }

            public override int Width()
            {
                return topPositionSpans.Width();
            }

            public override void Collect(SpanCollector collector)
            {
                if (topPositionSpans != null)
                    topPositionSpans.Collect(collector);
            }

            public override string ToString()
            {
                return "spanOr(" + this + ")@" + DocID() + ": " + StartPosition() + " - " + EndPosition();
            }

            internal long cost = -1;
            public override long Cost()
            {
                if (cost == -1)
                {
                    cost = 0;
                    foreach (Spans spans in subSpans)
                    {
                        cost += spans.Cost();
                    }
                }

                return cost;
            }

            private readonly SpanDisiPriorityQueue byDocQueue;
            private readonly PriorityQueue<Spans> byPositionQueue;
            private readonly List<Spans> subSpans;
            public AnonymousSpans(SpanDisiPriorityQueue byDocQueue, PriorityQueue<Spans> byPositionQueue, List<Spans> subSpans)
            {
                this.byDocQueue = byDocQueue;
                this.byPositionQueue = byPositionQueue;
                this.subSpans = subSpans;
            }
        }

        private readonly SpanOrQuery pclass;
    }
}
