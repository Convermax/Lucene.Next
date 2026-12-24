using J2N;
using Lucene.Search;

namespace Lucene.Queries.Spans;

public class AssertingSpanQuery : SpanQuery
{
    private readonly SpanQuery @in;
    public AssertingSpanQuery(SpanQuery @in)
    {
        this.@in = @in;
    }

    public override string GetField()
    {
        return @in.GetField();
    }

    public override string ToString(string field)
    {
        return "AssertingSpanQuery(" + @in.ToString(field) + ")";
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight weight = @in.CreateWeight(searcher, scoreMode, boost);
        return new AssertingSpanWeight(searcher, weight);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query q = @in.Rewrite(indexSearcher);
        if (q == @in)
        {
            return base.Rewrite(indexSearcher);
        }
        else if (q is SpanQuery)
        {
            return new AssertingSpanQuery((SpanQuery)(q));
        }
        else
        {
            return q;
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor);
    }

    public virtual Query Clone()
    {
        return new AssertingSpanQuery(@in);
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo(GetType().Cast<AssertingSpanQuery>(o));
    }

    private bool EqualsTo(AssertingSpanQuery other)
    {
        return @in.Equals(other.@in);
    }

    public override int GetHashCode()
    {
        return (@in == null) ? 0 : @in.GetHashCode();
    }
}
