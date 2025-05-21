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
internal sealed class SortedNumericDocValuesSetQuery : Query, Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(SortedNumericDocValuesSetQuery));
    private readonly string field;
    private readonly DocValuesLongHashSet numbers;
    internal SortedNumericDocValuesSetQuery(string field, long[] numbers)
    {
        this.field = Objects.RequireNonNull(field);
        DummyArrays.Sort(numbers);
        this.numbers = new DocValuesLongHashSet(numbers);
    }

    public override bool Equals(object other)
    {
        if (SameClassAs(other) == false)
        {
            return false;
        }

        SortedNumericDocValuesSetQuery that = (SortedNumericDocValuesSetQuery)(other);
        return field.Equals(that.field) && numbers.Equals(that.numbers);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(ClassHash(), field, numbers);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string defaultField)
    {
        return new StringBuilder().Append(field).Append(": ").Append(numbers.ToString()).ToString();
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(field) + RamUsageEstimator.SizeOfObject(numbers);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (numbers.Count() == 0)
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
            return value >= this.pclass.numbers.minValue && value <= this.pclass.numbers.maxValue && this.pclass.numbers.Contains(value);
        }

        public override float MatchCost()
        {
            // 2 comparisions, possible lookup in the set
            return 5;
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
            int count = values.DocValueCount();
            for (int i = 0; i < count; i++)
            {
                long value = values.NextValue();
                if (value < this.pclass.numbers.minValue)
                {
                    continue;
                }
                else if (value > this.pclass.numbers.maxValue)
                {
                    // values are sorted, terminate
                    return false;
                }
                else if (this.pclass.numbers.Contains(value))
                {
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost()
        {
            // 2 comparisons, possible lookup in the set
            return 5;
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

            SortedNumericDocValues values = DocValues.GetSortedNumeric(context.Reader(), this.pclass.field);
            NumericDocValues singleton = DocValues.UnwrapSingleton(values);
            TwoPhaseIterator iterator;
            if (singleton != null)
            {
                iterator = new AnonymousTwoPhaseIterator(singleton, this, singleton);
            }
            else
            {
                iterator = new AnonymousTwoPhaseIterator1(values, this, values);
            }

            var scorer = new ConstantScoreScorer(Score(), scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly SortedNumericDocValuesSetQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, SortedNumericDocValuesSetQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }
}
