using Lucene.Index;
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

namespace Lucene.Search;
public sealed class MatchAllDocsQuery : Query
{
    /// <summary>
    /// A singleton instance
    /// </summary>
    public static readonly MatchAllDocsQuery INSTANCE = new MatchAllDocsQuery();
    /// <summary>
    /// Default constructor
    /// </summary>
    /// <remarks>@deprecatedUse {@link MatchAllDocsQuery#INSTANCE}</remarks>
    public MatchAllDocsQuery() : base()
    {
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Query query, float score, ScoreMode scoreMode) : base(query, score)
        {
            this.scoreMode = scoreMode;
        }

        public override string ToString()
        {
            return "weight(" + this + ")";
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return ConstantScoreScorerSupplier.MatchAll(Score(), scoreMode, context.Reader().MaxDoc());
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return context.Reader().NumDocs();
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.scoreMode = scoreMode;
        }
    }

    public override string ToString(string field)
    {
        return "*:*";
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o);
    }

    public override int GetHashCode()
    {
        return ClassHash();
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}