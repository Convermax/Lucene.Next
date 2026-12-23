using Lucene.Index;
using Lucene.Search;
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
internal sealed class SortedNumericDocValuesRangeQuery : NumericDocValuesRangeQuery
{
    internal SortedNumericDocValuesRangeQuery(string field, long lowerValue, long upperValue) : base(field, lowerValue, upperValue)
    {
    }

    public override bool Equals(Query obj)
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
        return Objects.Hash(ClassHash(), field?.GetHashCode() ?? 0, lowerValue.GetHashCode(), upperValue.GetHashCode());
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
            return MatchNoDocsQuery.INSTANCE;
        }

        long globalMin = DocValuesSkipper.GlobalMinValue(indexSearcher.GetIndexReader(), field);
        long globalMax = DocValuesSkipper.GlobalMaxValue(indexSearcher.GetIndexReader(), field);
        if (lowerValue > globalMax || upperValue < globalMin)
        {
            return MatchNoDocsQuery.INSTANCE;
        }

        if (lowerValue <= globalMin && upperValue >= globalMax)
        {
            if (DocValuesSkipper.GlobalDocCount(indexSearcher.GetIndexReader(), field) == indexSearcher.GetIndexReader().MaxDoc())
            {
                return MatchAllDocsQuery.INSTANCE;
            }
            else
            {
                return new FieldExistsQuery(field);
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousSortedSkipperScorerSupplier : SortedSkipperScorerSupplier
    {
        protected override long GetLowerValue()
        {
            return this.pclass.lowerValue;
        }

        protected override long GetUpperValue()
        {
            return this.pclass.upperValue;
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
                if (predicate(singleton.LongValue()))
                {
                    break;
                }
            }

            return doc;
        }

        private readonly Lucene.Index.DocValuesSkipper skipper;
        private readonly Lucene.Search.SortField sortField;
        private readonly float score;
        private readonly Lucene.Search.ScoreMode scoreMode;
        private readonly SortedNumericDocValuesRangeQuery pclass;
        private readonly NumericDocValues singleton;
        public AnonymousSortedSkipperScorerSupplier(Lucene.Index.DocValuesSkipper skipper, Lucene.Search.SortField sortField, float score, Lucene.Search.ScoreMode scoreMode, SortedNumericDocValuesRangeQuery pclass, NumericDocValues singleton) : base(skipper, sortField, score, scoreMode)
        {
            this.skipper = skipper;
            this.sortField = sortField;
            this.scoreMode = scoreMode;
            this.pclass = pclass;
            this.singleton = singleton;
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

            int maxDoc = context.Reader().MaxDoc();
            int count = DocCountIgnoringDeletes(context);
            if (count == 0)
            {
                return null;
            }
            else if (count == maxDoc)
            {
                return ConstantScoreScorerSupplier.MatchAll(Score(), scoreMode, maxDoc);
            }

            SortedNumericDocValues values = DocValues.GetSortedNumeric(context.Reader(), this.pclass.field);
            NumericDocValues singleton = DocValues.UnwrapSingleton(values);
            DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.field);
            if (singleton != null)
            {
                if (skipper != null)
                {
                    SortField primarySortField = CanUsePrimarySortShortcut(context.Reader(), this.pclass.field, skipper);
                    if (primarySortField != null)
                    {
                        return GetScorerSupplierFromDensePrimarySort(singleton, skipper, primarySortField);
                    }
                }

                // A single two-phase iterator covers every density: its approximation rides the skipper
                // (no over-scan), its intoBitSet bulk-evaluates dense blocks, and YES runs collect as
                // ranges. The bulk scorer unwraps it and picks the right strategy from there.
                return ConstantScoreScorerSupplier.FromIterator(TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(singleton, skipper, this.pclass.lowerValue, this.pclass.upperValue)), Score(), scoreMode, maxDoc);
            }

            return ConstantScoreScorerSupplier.FromIterator(TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(values, skipper, this.pclass.lowerValue, this.pclass.upperValue)), Score(), scoreMode, maxDoc);
        }

        public override int Count(LeafReaderContext context)
        {
            int maxDoc = context.Reader().MaxDoc();
            int cnt = DocCountIgnoringDeletes(context);
            if (cnt == maxDoc)
            {
                // Return LeafReader#numDocs that accounts for deleted documents as well
                return context.Reader().NumDocs();
            }

            return cnt;
        }

        /* Returns
         * # docs within the query range ignoring any deleted documents
         * -1 if # docs cannot be determined efficiently
         */
        private int DocCountIgnoringDeletes(LeafReaderContext context)
        {
            DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.field);
            if (skipper != null)
            {
                if (skipper.MinValue() > this.pclass.upperValue || skipper.MaxValue() < this.pclass.lowerValue)
                {
                    return 0;
                }

                if (skipper.DocCount() == context.Reader().MaxDoc() && skipper.MinValue() >= this.pclass.lowerValue && skipper.MaxValue() <= this.pclass.upperValue)
                {
                    return context.Reader().MaxDoc();
                }
            }

            return -1;
        }

        private ScorerSupplier GetScorerSupplierFromDensePrimarySort(NumericDocValues singleton, DocValuesSkipper skipper, SortField sortField)
        {
            return new AnonymousSortedSkipperScorerSupplier(skipper, sortField, Score(), scoreMode, this.pclass, singleton);
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly SortedNumericDocValuesRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, SortedNumericDocValuesRangeQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    /// <summary>
    /// Returns the primary sort field if it is safe to use the {@link SortedSkipperScorerSupplier}
    /// range shortcuts for this query, or {@code null} if the shortcut cannot be applied.
    ///
    /// <p>The shortcuts ({@code skipperMinDocId=0} and {@code skipperMaxDocId=docCount}) assume that
    /// docs without a value do not appear within or before the matching doc-ID range. This requires
    /// that the field is dense (every doc has a value, {@code docCount == reader.maxDoc()}).
    /// </summary>

    private static SortField CanUsePrimarySortShortcut(LeafReader reader, string field, DocValuesSkipper skipper)
    {
        SortField sf = Sort.GetPrimarySortField(reader);
        if (sf == null || sf.GetField().Equals(field) == false)
        {
            return null;
        }

        if (skipper.DocCount() != reader.MaxDoc())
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