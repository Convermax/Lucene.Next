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

namespace Lucene.Document;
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

    public override bool Equals(Query obj)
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
        return Objects.Hash(ClassHash(), field?.GetHashCode() ?? 0, lowerValue?.GetHashCode() ?? 0, upperValue?.GetHashCode() ?? 0, lowerInclusive.GetHashCode(), upperInclusive.GetHashCode());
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
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousConstantScoreScorerSupplier : ConstantScoreScorerSupplier
    {
        public override DocIdSetIterator GetEnumerator(long leadCost)
        {
            long minOrd = this.pclass.MinOrd(values);
            long maxOrd = this.pclass.MaxOrd(values);
            // no terms matched in this segment
            if (minOrd > maxOrd || (skipper != null && (minOrd > skipper.MaxValue() || maxOrd < skipper.MinValue())))
            {
                return DocIdSetIterator.Empty();
            }

            // all terms matched in this segment
            if (skipper != null && skipper.DocCount() == context.Reader().MaxDoc() && skipper.MinValue() >= minOrd && skipper.MaxValue() <= maxOrd)
            {
                return DocIdSetIterator.All(skipper.DocCount());
            }

            // A single two-phase iterator covers every density: its approximation rides the
            // skipper (no over-scan) and its intoBitSet bulk-evaluates blocks (YES runs set at
            // once, YES_IF_PRESENT runs marked by presence, MAYBE runs confirmed per doc). The bulk
            // scorer unwraps it and picks the right strategy from there.
            if (singleton != null)
            {
                return TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForOrdinalRange(singleton, skipper, minOrd, maxOrd));
            }

            return TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForOrdinalRange(values, skipper, minOrd, maxOrd));
        }

        public override long Cost()
        {
            return values.Cost();
        }

        private readonly float score;
        private readonly Lucene.Search.ScoreMode scoreMode;
        private readonly int maxDoc;
        private readonly SortedSetDocValues values;
        private readonly DocValuesSkipper skipper;
        private readonly LeafReaderContext context;
        private readonly SortedDocValues singleton;
        private readonly SortedSetDocValuesRangeQuery pclass;

        public AnonymousConstantScoreScorerSupplier(float score, Lucene.Search.ScoreMode scoreMode, int maxDoc, SortedSetDocValues values, DocValuesSkipper skipper, LeafReaderContext context, SortedDocValues singleton, SortedSetDocValuesRangeQuery pclass) : base(score, scoreMode, maxDoc)
        {
            this.scoreMode = scoreMode;
            this.values = values;
            this.skipper = skipper;
            this.context = context;
            this.singleton = singleton;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousSortedSkipperScorerSupplier : SortedSkipperScorerSupplier
    {
        internal long minOrd = -1, maxOrd = -1;
        protected override long GetLowerValue()
        {
            if (minOrd == -1)
            {
                minOrd = this.pclass.MinOrd(values);
            }

            return minOrd;
        }

        protected override long GetUpperValue()
        {
            if (maxOrd == -1)
            {
                maxOrd = this.pclass.MaxOrd(values);
            }

            return maxOrd;
        }

        protected override int NextDoc(int startDocId, LongPredicate predicate)
        {
            int doc = singleton.DocID();
            if (startDocId > doc)
            {
                doc = singleton.Advance(startDocId);
            }

            for (; doc < DocIdSetIterator.NO_MORE_DOCS; doc = singleton.NextDoc())
            {
                if (predicate(singleton.OrdValue()))
                {
                    break;
                }
            }

            return doc;
        }

        private readonly SortedSetDocValuesRangeQuery pclass;
        private readonly Lucene.Index.DocValuesSkipper skipper;
        private readonly Lucene.Search.SortField sortField;
        private readonly float score;
        private readonly Lucene.Search.ScoreMode scoreMode;
        private readonly SortedSetDocValues values;
        private readonly SortedDocValues singleton;
        public AnonymousSortedSkipperScorerSupplier(Lucene.Index.DocValuesSkipper skipper, Lucene.Search.SortField sortField, float score, Lucene.Search.ScoreMode scoreMode, SortedSetDocValues values, SortedDocValues singleton, SortedSetDocValuesRangeQuery pclass) : base(skipper, sortField, score, scoreMode)
        {
            this.pclass = pclass;
            this.skipper = skipper;
            this.sortField = sortField;
            this.scoreMode = scoreMode;
            this.values = values;
            this.singleton = singleton;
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
            SortedDocValues singleton = DocValues.UnwrapSingleton(values);
            if (singleton != null && skipper != null)
            {
                SortField primarySortField = CanUsePrimarySortShortcut(context.Reader(), this.pclass.field, skipper.DocCount());
                if (primarySortField != null)
                {
                    return GetScorerSupplierFromDensePrimarySort(singleton, values, skipper, primarySortField);
                }
            }

            // implement ScorerSupplier, since we do some expensive stuff to make a scorer
            return new AnonymousConstantScoreScorerSupplier(Score(), scoreMode, context.Reader().MaxDoc(), values, skipper, context, singleton, this.pclass);
        }

        public override int Count(LeafReaderContext context)
        {
            if (context.Reader().GetFieldInfos().FieldInfo(this.pclass.field) == null)
            {
                return 0;
            }

            SortedSetDocValues values = DocValues.GetSortedSet(context.Reader(), this.pclass.field);
            long minOrd = this.pclass.MinOrd(values);
            long maxOrd = this.pclass.MaxOrd(values);
            if (minOrd > maxOrd)
            {
                return 0;
            }

            DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.field);
            if (skipper != null)
            {
                if (minOrd > skipper.MaxValue() || maxOrd < skipper.MinValue())
                {
                    return 0;
                }

                if (skipper.DocCount() == context.Reader().MaxDoc() && skipper.MinValue() >= minOrd && skipper.MaxValue() <= maxOrd)
                {
                    return context.Reader().NumDocs();
                }
            }

            return -1;
        }

        private ScorerSupplier GetScorerSupplierFromDensePrimarySort(SortedDocValues singleton, SortedSetDocValues values, DocValuesSkipper skipper, SortField sortField)
        {
            return new AnonymousSortedSkipperScorerSupplier(skipper, sortField, Score(), scoreMode, values, singleton, this.pclass);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly SortedSetDocValuesRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, SortedSetDocValuesRangeQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    private long MinOrd(SortedSetDocValues values)
    {
        long minOrd;
        if (lowerValue == null)
        {
            minOrd = 0;
        }
        else
        {
            long ord = values.LookupTerm(lowerValue);
            if (ord < 0)
            {
                minOrd = -1 - ord;
            }
            else if (lowerInclusive)
            {
                minOrd = ord;
            }
            else
            {
                minOrd = ord + 1;
            }
        }

        return minOrd;
    }

    private long MaxOrd(SortedSetDocValues values)
    {
        long maxOrd;
        if (upperValue == null)
        {
            maxOrd = values.GetValueCount() - 1;
        }
        else
        {
            long ord = values.LookupTerm(upperValue);
            if (ord < 0)
            {
                maxOrd = -2 - ord;
            }
            else if (upperInclusive)
            {
                maxOrd = ord;
            }
            else
            {
                maxOrd = ord - 1;
            }
        }

        return maxOrd;
    }

    /// <summary>
    /// Returns the primary sort field if it is safe to use the {@link SortedSkipperScorerSupplier}
    /// range shortcuts for this query, or {@code null} if the shortcut cannot be applied.
    ///
    /// <p>The shortcuts assume that docs without a value do not appear before or within the matching
    /// doc-ID range. This requires that the field is dense (every doc has a value, {@code docCount ==
    /// reader.maxDoc()}).
    /// </summary>

    private static SortField CanUsePrimarySortShortcut(LeafReader reader, string field, int docCount)
    {
        SortField sf = Sort.GetPrimarySortField(reader);
        if (sf == null || sf.GetField().Equals(field) == false)
        {
            return null;
        }

        if (docCount != reader.MaxDoc())
        {
            return null;
        }

        if (reader.GetMetaData().hasBlocks)
        {
            // Only the blocks are sorted, by the sort key of their parent. The values of the documents
            // inside a block say nothing about their position, so the matching documents are not a
            // contiguous doc-ID range.
            return null;
        }

        return sf;
    }
}