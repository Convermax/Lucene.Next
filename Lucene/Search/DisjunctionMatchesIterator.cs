using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="IMatchesIterator"/> that combines matches from a set of sub-iterators
/// </para>
/// <para>
/// Matches are sorted by their start positions, and then by their end positions, so that prefixes
/// sort first. Matches may overlap, or be duplicated if they appear in more than one of the
/// sub-iterators.
/// </para>
/// </summary>
internal sealed class DisjunctionMatchesIterator : IMatchesIterator
{
    /// <summary>
    /// <para>
    /// Create a <see cref="DisjunctionMatchesIterator"/> over a list of terms
    /// </para>
    /// <para>
    /// Only terms that have at least one match in the given document will be included
    /// </para>
    /// </summary>
    internal static IMatchesIterator FromTerms(LeafReaderContext context, int doc, Query query, string field, IList<Term> terms)
    {
        Objects.RequireNonNull(field);
        foreach (Term term in terms)
        {
            if (Objects.Equals(field, term.Field()) == false)
            {
                throw new ArgumentException("Tried to generate iterator from terms in multiple fields: expected [" + field + "] but got [" + term.Field() + "]");
            }
        }

        return FromTermsEnum(context, doc, query, field, AsBytesRefIterator(terms));
    }

    private static IBytesRefIterator AsBytesRefIterator(IList<Term> terms)
    {
        return new AnonymousBytesRefIterator(terms);
    }

    private sealed class AnonymousBytesRefIterator : IBytesRefIterator
    {
        internal int i = 0;
        public BytesRef Next()
        {
            if (i >= terms.Count)
                return null;
            return terms[i++].Bytes();
        }

        private readonly IList<Term> terms;
        public AnonymousBytesRefIterator(IList<Term> terms)
        {
            this.terms = terms;
        }
    }

    /// <summary>
    /// <para>
    /// Create a <see cref="DisjunctionMatchesIterator"/> over a list of terms extracted from a <see cref="IBytesRefIterator"/>
    /// </para>
    /// <para>
    /// Only terms that have at least one match in the given document will be included
    /// </para>
    /// </summary>
    internal static IMatchesIterator FromTermsEnum(LeafReaderContext context, int doc, Query query, string field, IBytesRefIterator terms)
    {
        Objects.RequireNonNull(field);
        Terms t = Terms.GetTerms(context.Reader(), field);
        TermsEnum te = t.GetEnumerator();
        PostingsEnum reuse = null;
        for (BytesRef term = terms.Next(); term != null; term = terms.Next())
        {
            if (te.SeekExact(term))
            {
                PostingsEnum pe = te.Postings(reuse, PostingsEnum.Offsets);
                if (pe.Advance(doc) == doc)
                {
                    return new TermsEnumDisjunctionMatchesIterator(new TermMatchesIterator(query, pe), terms, te, doc, query);
                }
                else
                {
                    reuse = pe;
                }
            }
        }

        return null;
    }

    // MatchesIterator over a set of terms that only loads the first matching term at construction,
    // waiting until the iterator is actually used before it loads all other matching terms.
    private class TermsEnumDisjunctionMatchesIterator : IMatchesIterator
    {
        private readonly IMatchesIterator first;
        private readonly IBytesRefIterator terms;
        private readonly TermsEnum te;
        private readonly int doc;
        private readonly Query query;
        private IMatchesIterator it = null;
        internal TermsEnumDisjunctionMatchesIterator(IMatchesIterator first, IBytesRefIterator terms, TermsEnum te, int doc, Query query)
        {
            this.first = first;
            this.terms = terms;
            this.te = te;
            this.doc = doc;
            this.query = query;
        }

        private void Init()
        {
            IList<IMatchesIterator> mis = new List<IMatchesIterator>();
            mis.Add(first);
            PostingsEnum reuse = null;
            for (BytesRef term = terms.Next(); term != null; term = terms.Next())
            {
                if (te.SeekExact(term))
                {
                    PostingsEnum pe = te.Postings(reuse, PostingsEnum.Offsets);
                    if (pe.Advance(doc) == doc)
                    {
                        mis.Add(new TermMatchesIterator(query, pe));
                        reuse = null;
                    }
                    else
                    {
                        reuse = pe;
                    }
                }
            }

            it = FromSubIterators(mis);
        }

        public virtual bool Next()
        {
            if (it == null)
            {
                Init();
            }

            if (Asserts.Enabled && !(it != null))
                throw new InvalidOperationException("it!=null");
            return it.Next();
        }

        public virtual int StartPosition()
        {
            return it.StartPosition();
        }

        public virtual int EndPosition()
        {
            return it.EndPosition();
        }

        public virtual int StartOffset()
        {
            return it.StartOffset();
        }

        public virtual int EndOffset()
        {
            return it.EndOffset();
        }

        public virtual IMatchesIterator GetSubMatches()
        {
            return it.GetSubMatches();
        }

        public virtual Query GetQuery()
        {
            return it.GetQuery();
        }
    }

    internal static IMatchesIterator FromSubIterators(IList<IMatchesIterator> mis)
    {
        if (mis.Count == 0)
            return null;
        if (mis.Count == 1)
            return mis[0];
        return new DisjunctionMatchesIterator(mis);
    }

    private readonly PriorityQueue<IMatchesIterator> queue;
    private bool started = false;
    private DisjunctionMatchesIterator(IList<IMatchesIterator> matches)
    {
        queue = PriorityQueue<IMatchesIterator>.UsingLessThan<IMatchesIterator>(matches.Count, (a, b) =>
        {
            if (a.StartPosition() == -1 && b.StartPosition() == -1)
            {
                try
                {
                    return a.StartOffset() < b.StartOffset() || (a.StartOffset() == b.StartOffset() && a.EndOffset() <= b.EndOffset());
                }
                catch (IOException e)
                {
                    throw new ArgumentException("Failed to retrieve term offset", e);
                }
            }

            return a.StartPosition() < b.StartPosition() || (a.StartPosition() == b.StartPosition() && a.EndPosition() <= b.EndPosition());
        });
        foreach (IMatchesIterator mi in matches)
        {
            if (mi.Next())
            {
                queue.Add(mi);
            }
        }
    }

    public bool Next()
    {
        if (started == false)
        {
            started = true;
            return queue.Size() > 0;
        }

        if (queue.Top().Next() == false)
        {
            queue.Pop();
        }

        if (queue.Size() > 0)
        {
            queue.UpdateTop();
            return true;
        }

        return false;
    }

    public int StartPosition()
    {
        return queue.Top().StartPosition();
    }

    public int EndPosition()
    {
        return queue.Top().EndPosition();
    }

    public int StartOffset()
    {
        return queue.Top().StartOffset();
    }

    public int EndOffset()
    {
        return queue.Top().EndOffset();
    }

    public IMatchesIterator GetSubMatches()
    {
        return queue.Top().GetSubMatches();
    }

    public Query GetQuery()
    {
        return queue.Top().GetQuery();
    }
}
