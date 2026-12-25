using System.Collections;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Utility class to help extract the set of sub queries that have matched from a larger query.
/// </para>
/// <para>
/// Individual subqueries may be wrapped using <c>WrapQuery(string, Query)</c>, and the matching
/// queries for a particular document can then be pulled from the parent Query's <see cref="IMatches"/>
/// object by calling <c>FindNamedMatches(Matches)</c>
/// </para>
/// </summary>
public class NamedMatches : IMatches
{
    private readonly IMatches @in;
    private readonly string name;
    /// <summary>
    /// Wraps a <see cref="IMatches"/> object and associates a name with it
    /// </summary>
    public NamedMatches(string name, IMatches @in)
    {
        this.@in = Objects.RequireNonNull(@in);
        this.name = name;
    }

    /// <summary>
    /// Returns the name of this <see cref="IMatches"/>
    /// </summary>
    public virtual string GetName()
    {
        return name;
    }

    public virtual IMatchesIterator GetMatches(string field)
    {
        return @in.GetMatches(field);
    }

    public virtual ICollection<IMatches> GetSubMatches()
    {
        return Collections.Singleton(@in);
    }

    public virtual IEnumerator<string> GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    /// <summary>
    /// Wrap a Query so that it associates a name with its <see cref="IMatches"/>
    /// </summary>
    public static Query WrapQuery(string name, Query @in)
    {
        return new NamedQuery(name, @in);
    }

    /// <summary>
    /// Finds all <see cref="NamedMatches"/> in a <see cref="IMatches"/> tree
    /// </summary>
    public static IList<NamedMatches> FindNamedMatches(IMatches matches)
    {
        IList<NamedMatches> nm = new List<NamedMatches>();
        ArrayDeque<IMatches> toProcess = new ArrayDeque<IMatches>();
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
            public override IMatches Matches(LeafReaderContext context, int doc)
            {
                IMatches m = @in.Matches(context, doc);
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
            QueryVisitor sub = visitor.GetSubVisitor(Occur.MUST, this);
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
