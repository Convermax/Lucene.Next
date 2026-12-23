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
public sealed class FunctionMatchQuery : Query
{
    internal static readonly float DEFAULT_MATCH_COST = 100;
    private readonly DoubleValuesSource source;
    private readonly Func<double, bool> filter;
    // not used in equals/hashCode
    private readonly float matchCost;
    /// <summary>
    /// Create a FunctionMatchQuery with default TwoPhaseIterator matchCost - {@link
    /// #DEFAULT_MATCH_COST} = {@value #DEFAULT_MATCH_COST}
    /// </summary>
    /// <param name = "source">a {@link DoubleValuesSource} to use for values</param>
    /// <param name = "filter">the predicate to match against</param>
    public FunctionMatchQuery(DoubleValuesSource source, Func<double, bool> filter) : this(source, filter, DEFAULT_MATCH_COST)
    {
    }

    /// <summary>
    /// Create a FunctionMatchQuery
    /// </summary>
    /// <param name = "source">a {@link DoubleValuesSource} to use for values</param>
    /// <param name = "filter">the predicate to match against</param>
    /// <param name = "matchCost">to be returned by {@link TwoPhaseIterator#matchCost()}</param>
    public FunctionMatchQuery(DoubleValuesSource source, Func<double, bool> filter, float matchCost)
    {
        this.source = source;
        this.filter = filter;
        this.matchCost = matchCost;
    }

    public override string ToString(string field)
    {
        return "FunctionMatchQuery(" + source.ToString() + ")";
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        DoubleValuesSource vs = source.Rewrite(searcher);
        return new AnonymousConstantScoreWeight(this, boost, this, vs, scoreMode);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return values.AdvanceExact(approximation.DocID()) && this.pclass.filter(values.DoubleValue());
        }

        public override float MatchCost()
        {
            // TODO maybe DoubleValuesSource should have a matchCost?
            return this.pclass.matchCost;
        }

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly FunctionMatchQuery pclass;
        private readonly DoubleValues values;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, FunctionMatchQuery pclass, DoubleValues values) : base(approximation)
        {
            this.approximation = approximation;
            this.pclass = pclass;
            this.values = values;
        }

    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            DoubleValues values = vs.GetValues(context, null);
            DocIdSetIterator approximation = DocIdSetIterator.All(context.Reader().MaxDoc());
            TwoPhaseIterator twoPhase = new AnonymousTwoPhaseIterator(approximation, pclass, values);
            var scorer = new ConstantScoreScorer(Score(), scoreMode, twoPhase);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return this.pclass.source.IsCacheable(ctx);
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly FunctionMatchQuery pclass;
        private readonly DoubleValuesSource vs;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, FunctionMatchQuery pclass, DoubleValuesSource vs, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.vs = vs;
            this.scoreMode = scoreMode;
        }
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || !SameClassAs(o))
            return false;
        FunctionMatchQuery that = (FunctionMatchQuery)(o);
        return Objects.Equals(source, that.source) && Objects.Equals(filter, that.filter);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(source?.GetHashCode() ?? 0, filter?.GetHashCode() ?? 0);
    }
}