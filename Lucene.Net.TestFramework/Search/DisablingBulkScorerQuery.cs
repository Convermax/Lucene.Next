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

namespace Lucene.Tests.Search;
public class DisablingBulkScorerQuery : Query
{
    private readonly Query query;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DisablingBulkScorerQuery(Query query)
    {
        this.query = query;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        if (query != rewritten)
        {
            return new DisablingBulkScorerQuery(rewritten);
        }

        return base.Rewrite(indexSearcher);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight @in = query.CreateWeight(searcher, scoreMode, boost);
        return new AnonymousFilterWeight(@in);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return scorerSupplier[leadCost];
        }

        public override long Cost()
        {
            return scorerSupplier.Cost();
        }

        public override BulkScorer BulkScorer()
        {
            return new Lucene.Search.Weight.DefaultBulkScorer(Get(long.MaxValue));
        }

        private readonly ScorerSupplier scorerSupplier;
        public AnonymousScorerSupplier(ScorerSupplier scorerSupplier)
        {
            this.scorerSupplier = scorerSupplier;
        }
    }

    private sealed class AnonymousFilterWeight : FilterWeight
    {
        public AnonymousFilterWeight(Weight weight) : base(weight)
        {
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier scorerSupplier = base.ScorerSupplier(context);
            return new AnonymousScorerSupplier(scorerSupplier);
        }
    }

    public override string ToString(string field)
    {
        return query.ToString(field);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor);
    }

    public override bool Equals(object obj)
    {
        return SameClassAs(obj) && query.Equals(((DisablingBulkScorerQuery)(obj)).query);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + query.GetHashCode();
    }
}