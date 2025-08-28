using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public sealed class BoostQuery : Query
{
    private readonly Query query;
    private readonly float boost;
    /// <summary>
    /// Sole constructor: wrap {@code query} in such a way that the produced scores will be boosted by
    /// {@code boost}.
    /// </summary>
    public BoostQuery(Query query, float boost)
    {
        this.query = Objects.RequireNonNull(query);
        if (float.IsFinite(boost) == false || boost.CompareTo(0F) < 0)
        {
            throw new ArgumentException("boost must be a positive float, got " + boost);
        }

        this.boost = boost;
    }

    /// <summary>
    /// Return the wrapped {@link Query}.
    /// </summary>
    public Query GetQuery()
    {
        return query;
    }

    /// <summary>
    /// Return the applied boost.
    /// </summary>
    public float GetBoost()
    {
        return boost;
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<BoostQuery>(other));
    }

    private bool EqualsTo(BoostQuery other)
    {
        return query.Equals(other.query) && FloatUtils.FloatToIntBits(boost) == FloatUtils.FloatToIntBits(other.boost);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + query.GetHashCode();
        h = 31 * h + FloatUtils.FloatToIntBits(boost);
        return h;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        if (boost == 1F)
        {
            return rewritten;
        }

        if (rewritten.GetType() == typeof(BoostQuery))
        {
            BoostQuery @in = (BoostQuery)(rewritten);
            return new BoostQuery(@in.query, boost * @in.boost);
        }

        if (rewritten.GetType() == typeof(MatchNoDocsQuery))
        {
            // bubble up MatchNoDocsQuery
            return rewritten;
        }

        if (boost == 0F && rewritten.GetType() != typeof(ConstantScoreQuery))
        {
            // so that we pass needScores=false
            return new BoostQuery(new ConstantScoreQuery(rewritten), 0F);
        }

        if (query != rewritten)
        {
            return new BoostQuery(rewritten, boost);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override string ToString(string field)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("(");
        builder.Append(query.ToString(field));
        builder.Append(")");
        builder.Append("^");
        builder.Append(boost.ToString("F1", CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return query.CreateWeight(searcher, scoreMode, this.boost * boost);
    }
}