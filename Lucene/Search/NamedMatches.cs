using System.Collections;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Utility class to help extract the set of sub queries that have matched from a larger query.
/// </para>
/// <para>
/// Individual subqueries may be wrapped using <c>WrapQuery(string, Query)</c>, and the matching
/// queries for a particular document can then be pulled from the parent Query's <see cref="Matches"/>
/// object by calling <c>FindNamedMatches(Matches)</c>
/// </para>
/// </summary>
public class NamedMatches : Matches
{
    private readonly Matches @in;
    private readonly string name;
    /// <summary>
    /// Wraps a <see cref="Matches"/> object and associates a name with it
    /// </summary>
    public NamedMatches(string name, Matches @in)
    {
        this.@in = Objects.RequireNonNull(@in);
        this.name = name;
    }

    /// <summary>
    /// Returns the name of this <see cref="Matches"/>
    /// </summary>
    public virtual string GetName()
    {
        return name;
    }

    public virtual MatchesIterator GetMatches(string field)
    {
        return @in.GetMatches(field);
    }

    public virtual ICollection<Matches> GetSubMatches()
    {
        return Collections.Singleton(@in);
    }

    public virtual IEnumerator<string> GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    /// <summary>
    /// Wrap a Query so that it associates a name with its <see cref="Matches"/>
    /// </summary>
    public static Query WrapQuery(string name, Query @in)
    {
        return new NamedQuery(name, @in);
    }

    /// <summary>
    /// Finds all <see cref="NamedMatches"/> in a <see cref="Matches"/> tree
    /// </summary>
    public static IList<NamedMatches> FindNamedMatches(Matches matches)
    {
        IList<NamedMatches> nm = new List<NamedMatches>();
        ArrayDeque<Matches> toProcess = new ArrayDeque<Matches>();
        toProcess.Add(matches);
        while (toProcess.Count > 0)
        {
            matches = toProcess.Pop();
            if (matches is NamedMatches namedMatches)
            {
                nm.Add(namedMatches);
            }

            toProcess.AddAll(matches.GetSubMatches());
        }

        return nm;
    }

    private class NamedQuery : Query
    {
        private readonly string name;
        private readonly Query @in;
        internal NamedQuery(string name, Query @in)
        {
            this.name = name;
            this.@in = @in;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight w = @in.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(w, this);
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override Matches Matches(LeafReaderContext context, int doc)
            {
                Matches m = @in.Matches(context, doc);
                if (m == null)
                {
                    return null;
                }

                return new NamedMatches(this.pclass.name, m);
            }

            private readonly NamedQuery pclass;
            public AnonymousFilterWeight(Weight w, NamedQuery pclass) : base(w)
            {
                this.pclass = pclass;
            }
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query rewritten = @in.Rewrite(indexSearcher);
            if (rewritten != @in)
            {
                return new NamedQuery(name, rewritten);
            }

            return this;
        }

        public override string ToString(string field)
        {
            return "NamedQuery(" + name + "," + @in.ToString(field) + ")";
        }

        public override void Visit(QueryVisitor visitor)
        {
            QueryVisitor sub = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
            @in.Visit(sub);
        }

        public override bool Equals(Query o)
        {
            if (this == o)
                return true;
            if (o == null || !SameClassAs(o))
                return false;
            NamedQuery that = (NamedQuery)o;
            return Objects.Equals(name, that.name) && Objects.Equals(@in, that.@in);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(name?.GetHashCode() ?? 0, @in?.GetHashCode() ?? 0);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
