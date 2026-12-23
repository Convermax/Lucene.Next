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
using Nito.Collections;

namespace Lucene.Search;
public class NamedMatches : Matches
{
    private readonly Matches @in;
    private readonly string name;
    /// <summary>
    /// Wraps a {@link Matches} object and associates a name with it
    /// </summary>
    public NamedMatches(string name, Matches @in)
    {
        this.@in = Objects.RequireNonNull(@in);
        this.name = name;
    }

    /// <summary>
    /// Returns the name of this {@link Matches}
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
    /// Wrap a Query so that it associates a name with its {@link Matches}
    /// </summary>
    public static Query WrapQuery(string name, Query @in)
    {
        return new NamedQuery(name, @in);
    }

    /// <summary>
    /// Finds all {@link NamedMatches} in a {@link Matches} tree
    /// </summary>
    public static IList<NamedMatches> FindNamedMatches(Matches matches)
    {
        IList<NamedMatches> nm = new List<NamedMatches>();
        Deque<Matches> toProcess = new Deque<Matches>();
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

            private readonly Lucene.Search.Weight w;
            private readonly NamedQuery pclass;
            public AnonymousFilterWeight(Lucene.Search.Weight w, NamedQuery pclass) : base(w)
            {
                this.w = w;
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
            NamedQuery that = (NamedQuery)(o);
            return Objects.Equals(name, that.name) && Objects.Equals(@in, that.@in);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(name?.GetHashCode() ?? 0, @in?.GetHashCode() ?? 0);
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}