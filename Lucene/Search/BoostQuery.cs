using System.Text;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="Query"/> wrapper that allows to give a boost to the wrapped query. Boost values that are
/// less than one will give less importance to this query compared to other ones while values that
/// are greater than one will give more importance to the scores returned by this query.
/// </para>
/// <para>
/// More complex boosts can be applied by using FunctionScoreQuery in the lucene-queries module
/// </para>
/// </summary>
public sealed class BoostQuery : Query
{
    private readonly Query query;
    private readonly float boost;
    /// <summary>
    /// Sole constructor: wrap <c>query</c> in such a way that the produced scores will be boosted by
    /// <c>boost</c>.
    /// </summary>
    public BoostQuery(Query query, float boost)
    {
        this.query = Objects.RequireNonNull(query);
        if (float.IsFinite(boost) == false || FloatUtils.Compare(boost, 0F) < 0)
        {
            throw new ArgumentException("boost must be a positive float, got " + JavaText.Format(boost));
        }

        this.boost = boost;
    }

    /// <summary>
    /// Return the wrapped <see cref="Query"/>.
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

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((BoostQuery)other);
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

        if (rewritten is BoostQuery @in)
        {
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
        builder.Append(JavaText.Format(boost));
        return builder.ToString();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return query.CreateWeight(searcher, scoreMode, this.boost * boost);
    }
}
