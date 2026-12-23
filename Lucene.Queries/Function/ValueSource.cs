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

namespace Lucene.Queries.Function;
public abstract class ValueSource: IEquatable<object>
{
    /// <summary>
    /// Gets the values for this reader and the context that was previously passed to createWeight().
    /// The values must be consumed in a forward docID manner, and you must call this method again to
    /// iterate through the values again.
    /// </summary>
    public abstract FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext);
    public abstract override bool Equals(object o);
    public abstract override int GetHashCode();
    /// <summary>
    /// description of field, used in explain()
    /// </summary>
    public abstract string Description();
    public override string ToString()
    {
        return Description();
    }

    /// <summary>
    /// Implementations should propagate createWeight to sub-ValueSources which can optionally store
    /// weight info in the context. The context object will be passed to getValues() where this info
    /// can be retrieved.
    /// </summary>
    public virtual void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
    }

    /// <summary>
    /// Returns a new non-threadsafe context map.
    /// </summary>
    public static Dictionary<object, object> NewContext(IndexSearcher searcher)
    {
        Dictionary<object, object> context = new IdentityHashMap<object, object>();
        context.Put("searcher", searcher);
        return context;
    }

    private class ScorableView : Scorable
    {
        internal readonly DoubleValues scores;
        internal int docId = -1;
        internal int scoresDocId = -1;
        internal float score = 0;
        public ScorableView(int docId, float score) : this(null)
        {
            this.docId = this.scoresDocId = docId;
            this.score = score;
        }

        public ScorableView(DoubleValues scores)
        {
            this.scores = scores == null ? DoubleValues.EMPTY : scores;
        }

        public override float Score()
        {
            // ensure we calculate the score at most once
            if (scoresDocId != docId)
            {
                scoresDocId = docId;
                if (scores.AdvanceExact(docId))
                {
                    score = (float)(scores.DoubleValue());
                }
                else
                {
                    score = 0;
                }
            }

            return score;
        }
    }

    /// <summary>
    /// Expose this ValueSource as a LongValuesSource
    /// </summary>
    public virtual LongValuesSource AsLongValuesSource()
    {
        return new WrappedLongValuesSource(this, null);
    }

    private class WrappedLongValuesSource : LongValuesSource
    {
        private readonly ValueSource @in;
        private readonly IndexSearcher searcher;
        public WrappedLongValuesSource(ValueSource @in, IndexSearcher searcher)
        {
            this.@in = @in;
            this.searcher = searcher;
        }

        public override Lucene.Search.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Dictionary<object, object> context = NewContext(searcher);
            var scorer = new ScorableView(scores);
            context.Put("scorer", scorer);
            FunctionValues fv = @in.GetValues(context, ctx);
            return new AnonymousLuceneUtilLongValues(fv, scorer);
        }

        private sealed class AnonymousLuceneUtilLongValues : Lucene.Search.LongValues
        {
            public override long LongValue()
            {
                return fv.LongVal(scorer.docId);
            }

            public override bool AdvanceExact(int doc)
            {
                scorer.docId = doc;
                return fv.Exists(doc);
            }

            private readonly FunctionValues fv;
            private readonly ScorableView scorer;
            public AnonymousLuceneUtilLongValues(FunctionValues fv, ScorableView scorer)
            {
                this.fv = fv;
                this.scorer = scorer;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            WrappedLongValuesSource that = (WrappedLongValuesSource)(o);
            return Objects.Equals(@in, that.@in);
        }

        public override int GetHashCode()
        {
            return @in.GetHashCode();
        }

        public override string ToString()
        {
            return @in.ToString();
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return new WrappedLongValuesSource(@in, searcher);
        }
    }

    /// <summary>
    /// Expose this ValueSource as a DoubleValuesSource
    /// </summary>
    public virtual DoubleValuesSource AsDoubleValuesSource()
    {
        return new WrappedDoubleValuesSource(this, null);
    }

    internal class WrappedDoubleValuesSource : DoubleValuesSource
    {
        internal readonly ValueSource @in;
        internal readonly IndexSearcher searcher;
        public WrappedDoubleValuesSource(ValueSource @in, IndexSearcher searcher)
        {
            this.@in = @in;
            this.searcher = searcher;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Dictionary<object, object> context = NewContext(searcher);
            var scorer = new ScorableView(scores);
            context.Put("scorer", scorer);
            FunctionValues fv = @in.GetValues(context, ctx);
            return new AnonymousDoubleValues(fv, scorer);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return fv.DoubleVal(scorer.docId);
            }

            public override bool AdvanceExact(int doc)
            {
                scorer.docId = doc;
                // ValueSource will return values even if exists() is false, generally a default
                // of some kind.  To preserve this behaviour with the iterator, we need to always
                // return 'true' here.
                return true;
            }

            private readonly FunctionValues fv;
            private readonly ScorableView scorer;
            public AnonymousDoubleValues(FunctionValues fv, ScorableView scorer)
            {
                this.fv = fv;
                this.scorer = scorer;
            }
        }

        public override bool NeedsScores()
        {
            // be on the safe side
            return true;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            Dictionary<object, object> context = NewContext(searcher);
            context.Put("scorer", new ScorableView(docId, scoreExplanation.GetValue().FloatValue()));
            FunctionValues fv = @in.GetValues(context, ctx);
            return fv.Explain(docId);
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return new WrappedDoubleValuesSource(@in, searcher);
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            WrappedDoubleValuesSource that = (WrappedDoubleValuesSource)(o);
            return Objects.Equals(@in, that.@in);
        }

        public override int GetHashCode()
        {
            return @in.GetHashCode();
        }

        public override string ToString()
        {
            return @in.ToString();
        }
    }

    public static ValueSource FromDoubleValuesSource(DoubleValuesSource @in)
    {
        return @in switch
        {
            WrappedDoubleValuesSource wrapped => wrapped.@in,
            _ => new FromDoubleValuesSourceClass(@in)
        };
    }

    private class FromDoubleValuesSourceClass : ValueSource
    {
        internal readonly DoubleValuesSource @in;
        public FromDoubleValuesSourceClass(DoubleValuesSource @in)
        {
            this.@in = @in;
        }

        /// <summary>
        /// Return the original DoubleValuesSource
        /// </summary>
        public override DoubleValuesSource AsDoubleValuesSource()
        {
            return @in;
        }

        public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
        {
            Scorable? scorer = (Scorable?)(context.TryGetValue("scorer", out var contextScorer) ? contextScorer : null);
            DoubleValues scores = scorer == null ? null : DoubleValuesSource.FromScorer(scorer);
            IndexSearcher searcher = (IndexSearcher)(context.TryGetValue("searcher", out var contextSearcher) ? contextSearcher : null);
            DoubleValues inner;
            if (searcher != null)
            {
                inner = @in.Rewrite(searcher).GetValues(readerContext, scores);
            }
            else
            {
                inner = @in.GetValues(readerContext, scores);
            }

            return new AnonymousFunctionValues(this, inner);
        }

        private sealed class AnonymousFunctionValues : FunctionValues
        {
            public override string ToString(int doc)
            {
                return this.pclass.@in.ToString();
            }

            public override float FloatVal(int doc)
            {
                if (inner.AdvanceExact(doc) == false)
                {
                    return 0;
                }

                return (float)(inner.DoubleValue());
            }

            public override double DoubleVal(int doc)
            {
                if (inner.AdvanceExact(doc) == false)
                {
                    return 0;
                }

                return inner.DoubleValue();
            }

            public override bool Exists(int doc)
            {
                return inner.AdvanceExact(doc);
            }

            private readonly FromDoubleValuesSourceClass pclass;
            private readonly DoubleValues inner;
            public AnonymousFunctionValues(FromDoubleValuesSourceClass pclass, DoubleValues inner)
            {
                this.pclass = pclass;
                this.inner = inner;
            }
        }

        public override SortField GetSortField(bool reverse)
        {
            // avoids indirection and supports a better needsScores()
            return @in.GetSortField(reverse);
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FromDoubleValuesSourceClass that = (FromDoubleValuesSourceClass)(o);
            return Objects.Equals(@in, that.@in);
        }

        public override int GetHashCode()
        {
            return @in.GetHashCode();
        }

        public override string Description()
        {
            return @in.ToString();
        }
    }

    //
    // Sorting by function
    //
    /// <summary>
    /// EXPERIMENTAL: This method is subject to change.
    /// 
    /// <p>Get the SortField for this ValueSource. Uses the {@link #getValues(java.util.Map,
    /// org.apache.lucene.index.LeafReaderContext)} to populate the SortField.
    /// </summary>
    /// <param name = "reverse">true if this is a reverse sort.</param>
    /// <returns>The {@link org.apache.lucene.search.SortField} for the ValueSource</returns>
    public virtual SortField GetSortField(bool reverse)
    {
        return new ValueSourceSortField(this, reverse);
    }

    internal class ValueSourceSortField : SortField
    {
        public ValueSourceSortField(ValueSource pclass, bool reverse) : base(pclass.Description(), SortField.Type.REWRITEABLE, reverse)
        {
            this.pclass = pclass;
        }

        public override SortField Rewrite(IndexSearcher searcher)
        {
            Dictionary<object, object> context = NewContext(searcher);
            this.pclass.CreateWeight(context, searcher);
            return new SortField(GetField(), new ValueSourceComparatorSource(pclass, context), GetReverse());
        }

        private readonly ValueSource pclass;
    }

    internal class ValueSourceComparatorSource : FieldComparatorSource
    {
        private readonly Dictionary<object, object> context;
        public ValueSourceComparatorSource(ValueSource pclass, Dictionary<object, object> context)
        {
            this.pclass = pclass;
            this.context = context;
        }

        public virtual FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            return new ValueSourceComparator(pclass, context, numHits);
        }
        private readonly ValueSource pclass;
    }

    /// <summary>
    /// Implement a {@link org.apache.lucene.search.FieldComparator} that works off of the {@link
    /// FunctionValues} for a ValueSource instead of the normal Lucene FieldComparator that works off
    /// of a FieldCache.
    /// </summary>
    internal class ValueSourceComparator : SimpleFieldComparator<double>
    {
        private readonly double[] values;
        private FunctionValues docVals;
        private double bottom;
        private readonly Dictionary<object, object> fcontext;
        private double topValue;
        internal ValueSourceComparator(ValueSource pclass, Dictionary<object, object> fcontext, int numHits)
        {
            this.pclass = pclass;
            this.fcontext = fcontext;
            values = new double[numHits];
        }

        public override int Compare(int slot1, int slot2)
        {
            return DoubleUtils.Compare(values[slot1], values[slot2]);
        }

        public override int CompareBottom(int doc)
        {
            return DoubleUtils.Compare(bottom, docVals.DoubleVal(doc));
        }

        public override void Copy(int slot, int doc)
        {
            values[slot] = docVals.DoubleVal(doc);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            docVals = this.pclass.GetValues(fcontext, context);
        }

        public override void SetBottom(int bottom)
        {
            this.bottom = values[bottom];
        }

        public override void SetTopValue(double value)
        {
            this.topValue = value;
        }

        public override double Value(int slot)
        {
            return values[slot];
        }

        public override int CompareTop(int doc)
        {
            double docValue = docVals.DoubleVal(doc);
            return DoubleUtils.Compare(topValue, docValue);
        }

        private readonly ValueSource pclass;
    }
}