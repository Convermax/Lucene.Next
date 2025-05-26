using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
internal sealed class SortedNumericDocValuesRangeQuery : Query
{
    private readonly string field;
    private readonly long lowerValue;
    private readonly long upperValue;
    internal SortedNumericDocValuesRangeQuery(string field, long lowerValue, long upperValue)
    {
        this.field = Objects.RequireNonNull(field);
        this.lowerValue = lowerValue;
        this.upperValue = upperValue;
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        SortedNumericDocValuesRangeQuery that = (SortedNumericDocValuesRangeQuery)(obj);
        return Objects.Equals(field, that.field) && lowerValue == that.lowerValue && upperValue == that.upperValue;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(ClassHash(), field, lowerValue, upperValue);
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

        return b.Append("[").Append(lowerValue).Append(" TO ").Append(upperValue).Append("]").ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (lowerValue == long.MinValue && upperValue == long.MaxValue)
        {
            return new FieldExistsQuery(field);
        }

        if (lowerValue > upperValue)
        {
            return new MatchNoDocsQuery();
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            long value = singleton.LongValue();
            return value >= this.pclass.lowerValue && value <= this.pclass.upperValue;
        }

        public override float MatchCost()
        {
            // 2 comparisons
            return 2;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator singleton;
        private readonly AnonymousConstantScoreWeight pclass;
        private readonly NumericDocValues singleton;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator singleton, AnonymousConstantScoreWeight pclass, NumericDocValues singleton) : base(singleton)
        {
            this.singleton = singleton;
            this.pclass = pclass;
            this.singleton = singleton;
        }
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                if (value < this.pclass.lowerValue)
                {
                    continue;
                }

                // Values are sorted, so the first value that is >= lowerValue is our best
                // candidate
                return value <= this.pclass.upperValue;
            }

            // all values were < lowerValue
            return false;
        }

        public override float MatchCost()
        {
            // 2 comparisons
            return 2;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly AnonymousConstantScoreWeight pclass;
        private readonly SortedNumericDocValues values;
        public AnonymousTwoPhaseIterator1(Org.Apache.Lucene.Search.DocIdSetIterator values, AnonymousConstantScoreWeight pclass, SortedNumericDocValues values) : base(values)
        {
            this.values = values;
            this.pclass = pclass;
            this.values = values;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (context.Reader().GetFieldInfos().FieldInfo(this.pclass.field) == null)
            {
                return null;
            }

            DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.field);
            if (skipper != null)
            {
                if (skipper.MinValue() > this.pclass.upperValue || skipper.MaxValue() < this.pclass.lowerValue)
                {
                    return null;
                }

                if (skipper.DocCount() == context.Reader().MaxDoc() && skipper.MinValue() >= this.pclass.lowerValue && skipper.MaxValue() <= this.pclass.upperValue)
                {
                    var scorer = new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.All(skipper.DocCount()));
                    return new DefaultScorerSupplier(scorer);
                }
            }

            SortedNumericDocValues values = DocValues.GetSortedNumeric(context.Reader(), this.pclass.field);
            NumericDocValues singleton = DocValues.UnwrapSingleton(values);
            TwoPhaseIterator iterator;
            if (singleton != null)
            {
                if (skipper != null)
                {
                    DocIdSetIterator psIterator = this.pclass.GetDocIdSetIteratorOrNullForPrimarySort(context.Reader(), singleton, skipper);
                    if (psIterator != null)
                    {
                        return new DefaultScorerSupplier(new ConstantScoreScorer(Score(), scoreMode, psIterator));
                    }
                }

                iterator = new AnonymousTwoPhaseIterator(singleton, this, singleton);
            }
            else
            {
                iterator = new AnonymousTwoPhaseIterator1(values, this, values);
            }

            if (skipper != null)
            {
                iterator = new DocValuesRangeIterator(iterator, skipper, this.pclass.lowerValue, this.pclass.upperValue, false);
            }

            var scorer = new ConstantScoreScorer(Score(), scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly SortedNumericDocValuesRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, SortedNumericDocValuesRangeQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    private DocIdSetIterator GetDocIdSetIteratorOrNullForPrimarySort(LeafReader reader, NumericDocValues numericDocValues, DocValuesSkipper skipper)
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
            if (skipper.MaxValue() <= upperValue)
            {
                minDocID = 0;
            }
            else
            {
                skipper.Advance(long.MinValue, upperValue);
                minDocID = NextDoc(skipper.MinDocID(0), numericDocValues, ((l) => l <= upperValue));
            }

            if (skipper.MinValue() >= lowerValue)
            {
                maxDocID = skipper.DocCount();
            }
            else
            {
                skipper.Advance(long.MinValue, lowerValue);
                maxDocID = NextDoc(skipper.MinDocID(0), numericDocValues, ((l) => l < lowerValue));
            }
        }
        else
        {
            if (skipper.MinValue() >= lowerValue)
            {
                minDocID = 0;
            }
            else
            {
                skipper.Advance(lowerValue, long.MaxValue);
                minDocID = NextDoc(skipper.MinDocID(0), numericDocValues, ((l) => l >= lowerValue));
            }

            if (skipper.MaxValue() <= upperValue)
            {
                maxDocID = skipper.DocCount();
            }
            else
            {
                skipper.Advance(upperValue, long.MaxValue);
                maxDocID = NextDoc(skipper.MinDocID(0), numericDocValues, ((l) => l > upperValue));
            }
        }

        return minDocID == maxDocID ? DocIdSetIterator.Empty() : DocIdSetIterator.Range(minDocID, maxDocID);
    }

    private static int NextDoc(int startDoc, NumericDocValues docValues, LongPredicate predicate)
    {
        int doc = docValues.DocID();
        if (startDoc > doc)
        {
            doc = docValues.Advance(startDoc);
        }

        for (; doc < DocIdSetIterator.NO_MORE_DOCS; doc = docValues.NextDoc())
        {
            if (predicate.Test(docValues.LongValue()))
            {
                break;
            }
        }

        return doc;
    }
}