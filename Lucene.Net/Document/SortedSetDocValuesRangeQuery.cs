using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Document;
internal sealed class SortedSetDocValuesRangeQuery : Query
{
    private readonly string field;
    private readonly BytesRef lowerValue;
    private readonly BytesRef upperValue;
    private readonly bool lowerInclusive;
    private readonly bool upperInclusive;
    internal SortedSetDocValuesRangeQuery(string field, BytesRef lowerValue, BytesRef upperValue, bool lowerInclusive, bool upperInclusive)
    {
        this.field = Objects.RequireNonNull(field);
        this.lowerValue = lowerValue;
        this.upperValue = upperValue;
        this.lowerInclusive = lowerInclusive && lowerValue != null;
        this.upperInclusive = upperInclusive && upperValue != null;
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        SortedSetDocValuesRangeQuery that = (SortedSetDocValuesRangeQuery)(obj);
        return Objects.Equals(field, that.field) && Objects.Equals(lowerValue, that.lowerValue) && Objects.Equals(upperValue, that.upperValue) && lowerInclusive == that.lowerInclusive && upperInclusive == that.upperInclusive;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(ClassHash(), field, lowerValue, upperValue, lowerInclusive, upperInclusive);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder b = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            b.Append(this.field).Append(":");
        }

        return b.Append(lowerInclusive ? "[" : "{").Append(lowerValue == null ? "*" : lowerValue).Append(" TO ").Append(upperValue == null ? "*" : upperValue).Append(upperInclusive ? "]" : "}").ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (lowerValue == null && upperValue == null)
        {
            return new FieldExistsQuery(field);
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            long ord = singleton.OrdValue();
            return ord >= minOrd && ord <= maxOrd;
        }

        public override float MatchCost()
        {
            // 2 comparisons
            return 2;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator singleton;
        private readonly SortedDocValues singleton;
        private readonly long minOrd;
        private readonly long maxOrd;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator singleton, SortedDocValues singleton, long minOrd, long maxOrd) : base(singleton)
        {
            this.singleton = singleton;
            this.singleton = singleton;
            this.minOrd = minOrd;
            this.maxOrd = maxOrd;
        }
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0; i < values.DocValueCount(); i++)
            {
                long ord = values.NextOrd();
                if (ord < minOrd)
                {
                    continue;
                }

                // Values are sorted, so the first ord that is >= minOrd is our best
                // candidate
                return ord <= maxOrd;
            }

            // all ords were < minOrd
            return false;
        }

        public override float MatchCost()
        {
            // 2 comparisons
            return 2;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly long minOrd;
        private readonly long maxOrd;
        public AnonymousTwoPhaseIterator1(Org.Apache.Lucene.Search.DocIdSetIterator values, long minOrd, long maxOrd) : base(values)
        {
            this.values = values;
            this.minOrd = minOrd;
            this.maxOrd = maxOrd;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            long minOrd;
            if (this.pclass.lowerValue == null)
            {
                minOrd = 0;
            }
            else
            {
                long ord = values.LookupTerm(this.pclass.lowerValue);
                if (ord < 0)
                {
                    minOrd = -1 - ord;
                }
                else if (this.pclass.lowerInclusive)
                {
                    minOrd = ord;
                }
                else
                {
                    minOrd = ord + 1;
                }
            }

            long maxOrd;
            if (this.pclass.upperValue == null)
            {
                maxOrd = values.GetValueCount() - 1;
            }
            else
            {
                long ord = values.LookupTerm(this.pclass.upperValue);
                if (ord < 0)
                {
                    maxOrd = -2 - ord;
                }
                else if (this.pclass.upperInclusive)
                {
                    maxOrd = ord;
                }
                else
                {
                    maxOrd = ord - 1;
                }
            }

            // no terms matched in this segment
            if (minOrd > maxOrd || (skipper != null && (minOrd > skipper.MaxValue() || maxOrd < skipper.MinValue())))
            {
                return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.Empty());
            }

            // all terms matched in this segment
            if (skipper != null && skipper.DocCount() == context.Reader().MaxDoc() && skipper.MinValue() >= minOrd && skipper.MaxValue() <= maxOrd)
            {
                return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.All(skipper.DocCount()));
            }

            SortedDocValues singleton = DocValues.UnwrapSingleton(values);
            TwoPhaseIterator iterator;
            if (singleton != null)
            {
                if (skipper != null)
                {
                    DocIdSetIterator psIterator = GetDocIdSetIteratorOrNullForPrimarySort(context.Reader(), singleton, skipper, minOrd, maxOrd);
                    if (psIterator != null)
                    {
                        return new ConstantScoreScorer(Score(), scoreMode, psIterator);
                    }
                }

                iterator = new AnonymousTwoPhaseIterator(singleton, singleton, minOrd, maxOrd);
            }
            else
            {
                iterator = new AnonymousTwoPhaseIterator1(values, minOrd, maxOrd);
            }

            if (skipper != null)
            {
                iterator = new DocValuesRangeIterator(iterator, skipper, minOrd, maxOrd, false);
            }

            return new ConstantScoreScorer(Score(), scoreMode, iterator);
        }

        public override long Cost()
        {
            return values.Cost();
        }

        private readonly AnonymousConstantScoreWeight pclass;
        private readonly SortedSetDocValues values;
        private readonly DocValuesSkipper skipper;
        private readonly LeafReaderContext context;
        public AnonymousScorerSupplier(AnonymousConstantScoreWeight pclass, SortedSetDocValues values, DocValuesSkipper skipper, LeafReaderContext context)
        {
            this.pclass = pclass;
            this.values = values;
            this.skipper = skipper;
            this.context = context;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (context.Reader().GetFieldInfos().FieldInfo(this.pclass.field) == null)
            {
                return null;
            }

            DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.field);
            SortedSetDocValues values = DocValues.GetSortedSet(context.Reader(), this.pclass.field);
            // implement ScorerSupplier, since we do some expensive stuff to make a scorer
            return new AnonymousScorerSupplier(this, values, skipper, context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly SortedSetDocValuesRangeQuery pclass;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, SortedSetDocValuesRangeQuery pclass) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
        }
    }

    private DocIdSetIterator GetDocIdSetIteratorOrNullForPrimarySort(LeafReader reader, SortedDocValues sortedDocValues, DocValuesSkipper skipper, long minOrd, long maxOrd)
    {
        if (skipper.DocCount() != reader.MaxDoc())
        {
            return null;
        }

        Sort indexSort = reader.GetMetaData().Sort();
        if (indexSort == null || indexSort.GetSort().Length == 0 || indexSort.GetSort()[0].GetField().Equals(field) == false)
        {
            return null;
        }

        int minDocID;
        int maxDocID;
        if (indexSort.GetSort()[0].GetReverse())
        {
            if (skipper.MaxValue() <= maxOrd)
            {
                minDocID = 0;
            }
            else
            {
                skipper.Advance(long.MinValue, maxOrd);
                minDocID = NextDoc(skipper.MinDocID(0), sortedDocValues, ((l) => l <= maxOrd));
            }

            if (skipper.MinValue() >= minOrd)
            {
                maxDocID = skipper.DocCount();
            }
            else
            {
                skipper.Advance(long.MinValue, minOrd);
                maxDocID = NextDoc(skipper.MinDocID(0), sortedDocValues, ((l) => l < minOrd));
            }
        }
        else
        {
            if (skipper.MinValue() >= minOrd)
            {
                minDocID = 0;
            }
            else
            {
                skipper.Advance(minOrd, long.MaxValue);
                minDocID = NextDoc(skipper.MinDocID(0), sortedDocValues, ((l) => l >= minOrd));
            }

            if (skipper.MaxValue() <= maxOrd)
            {
                maxDocID = skipper.DocCount();
            }
            else
            {
                skipper.Advance(maxOrd, long.MaxValue);
                maxDocID = NextDoc(skipper.MinDocID(0), sortedDocValues, ((l) => l > maxOrd));
            }
        }

        return minDocID == maxDocID ? DocIdSetIterator.Empty() : DocIdSetIterator.Range(minDocID, maxDocID);
    }

    private static int NextDoc(int startDoc, SortedDocValues docValues, LongPredicate predicate)
    {
        int doc = docValues.DocID();
        if (startDoc > doc)
        {
            doc = docValues.Advance(startDoc);
        }

        for (; doc < DocIdSetIterator.NO_MORE_DOCS; doc = docValues.NextDoc())
        {
            if (predicate.Test(docValues.OrdValue()))
            {
                break;
            }
        }

        return doc;
    }
}